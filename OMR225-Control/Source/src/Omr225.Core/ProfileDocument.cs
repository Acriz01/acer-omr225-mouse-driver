using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Omr225.Core
{
    /// <summary>
    /// A lossless editor for the vendor's UTF-16 .psf files. This is a FILE format,
    /// not a description of the USB protocol. In particular, DPI bytes are kept
    /// as vendor codes until their conversion has been verified independently.
    /// </summary>
    public sealed class ProfileDocument
    {
        private readonly List<string> lines;
        private readonly List<string> endings;
        private readonly Encoding encoding;
        private readonly string newline;
        public string SourcePath { get; private set; }
        public bool IsDirty { get; private set; }
        public string Name { get { return Get("ProfileName", "未命名設定檔"); } }

        private ProfileDocument(string text, Encoding encoding, string source)
        {
            this.encoding = encoding;
            newline = text.Contains("\r\n") ? "\r\n" : "\n";
            lines = new List<string>();
            endings = new List<string>();
            // Preserve each delimiter, including mixed line endings and a
            // missing final newline. Unknown vendor records remain byte-stable.
            foreach (Match match in Regex.Matches(text, "([^\\r\\n]*)(\\r\\n|\\r|\\n|$)"))
            {
                if (match.Length == 0) continue;
                lines.Add(match.Groups[1].Value);
                endings.Add(match.Groups[2].Value);
            }
            SourcePath = source;
            if (!lines.Any(l => l.Trim().Equals("[Setting]", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("這不是支援的 OMR225 PSF 設定檔（缺少 [Setting]）。");
        }

        public static ProfileDocument Load(string path)
        {
            FileInfo file = new FileInfo(path);
            if (file.Length > 4 * 1024 * 1024) throw new InvalidDataException("設定檔超過 4 MB，未載入。");
            byte[] bytes = File.ReadAllBytes(path);
            Encoding enc;
            int offset;
            if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254) { enc = new UnicodeEncoding(false, true, true); offset = 2; }
            else if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255) { enc = new UnicodeEncoding(true, true, true); offset = 2; }
            else if (bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191) { enc = new UTF8Encoding(true, true); offset = 3; }
            else { enc = new UTF8Encoding(false, true); offset = 0; }
            return new ProfileDocument(enc.GetString(bytes, offset, bytes.Length - offset), enc, Path.GetFullPath(path));
        }

        // New documents intentionally contain no invented hardware defaults.
        public static ProfileDocument CreateEmpty()
        {
            return new ProfileDocument("[Setting]\r\nProfileName=新設定檔\r\n", new UnicodeEncoding(false, true, true), null);
        }

        public static ProfileDocument CreateButtonDraft(string initialName = "新設定檔")
        {
            // Nine defaults from the original profile constructor, EXE
            // offsets 0x44420..0x44682, in UI order.
            string text = "[Setting]\r\nProfileName=新設定檔\r\n"
                + "Key0Name=左鍵\r\nKey0Value=100100\r\n"
                + "Key1Name=右鍵\r\nKey1Value=100200\r\n"
                + "Key2Name=中鍵\r\nKey2Value=100400\r\n"
                + "Key3Name=前進\r\nKey3Value=101000\r\n"
                + "Key4Name=後退\r\nKey4Value=100800\r\n"
                + "Key5Name=DPI+\r\nKey5Value=400200\r\n"
                + "Key6Name=DPI−\r\nKey6Value=400300\r\n"
                + "Key7Name=向左捲動\r\nKey7Value=600600\r\n"
                + "Key8Name=向右捲動\r\nKey8Value=600700\r\n";
            // Localize only a brand-new draft, never names from an imported file.
            var draft = new ProfileDocument(text, new UnicodeEncoding(false, true, true), null);
            draft.Set("ProfileName", initialName);
            draft.IsDirty = false;
            return draft;
        }

        private int Find(string key)
        {
            bool inSettings = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].TrimStart();
                if (line.StartsWith("[")) inSettings = line.Trim().Equals("[Setting]", StringComparison.OrdinalIgnoreCase);
                if (inSettings && line.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public bool Contains(string key) { return Find(key) >= 0; }
        public string Get(string key, string fallback)
        {
            int i = Find(key);
            return i < 0 ? fallback : lines[i].Substring(lines[i].IndexOf('=') + 1);
        }

        public void Set(string key, string value)
        {
            if (key == null || !Regex.IsMatch(key, "\\A[A-Za-z][A-Za-z0-9_]*\\z")) throw new ArgumentException("無效的設定鍵。");
            if (value == null || value.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0) throw new ArgumentException("設定值不可包含換行或 NUL。");
            int index = Find(key);
            if (index >= 0)
            {
                string updated = lines[index].Substring(0, lines[index].IndexOf('=') + 1) + value;
                if (lines[index] == updated) return;
                lines[index] = updated;
            }
            else
            {
                // Insert into [Setting], never append accidentally to another section.
                int section = lines.FindIndex(l => l.Trim().Equals("[Setting]", StringComparison.OrdinalIgnoreCase));
                int next = lines.FindIndex(section + 1, l => l.TrimStart().StartsWith("["));
                int insert = next < 0 ? lines.Count : next;
                if (insert > 0 && endings[insert - 1].Length == 0) endings[insert - 1] = newline;
                endings.Insert(insert, insert < lines.Count ? newline : "");
                lines.Insert(insert, key + "=" + value);
            }
            IsDirty = true;
        }

        public int Hex(string key, int fallback)
        {
            int value;
            return int.TryParse(Get(key, ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        public IList<ButtonMapping> Buttons()
        {
            List<ButtonMapping> result = new List<ButtonMapping>();
            for (int i = 0; i < 16; i++)
                if (Contains("Key" + i + "Name")) result.Add(new ButtonMapping(i, Get("Key" + i + "Name", ""), Get("Key" + i + "Value", "")));
            return result;
        }

        /// <summary>
        /// All nine controls. Older OEM files describe only six, so controls the
        /// file omits use the factory assignment. The document is not modified.
        /// </summary>
        public IList<ButtonMapping> CompleteButtons()
        {
            IList<ButtonMapping> result = Buttons();
            foreach (ButtonMapping factory in CreateButtonDraft().Buttons())
                if (!result.Any(b => b.Index == factory.Index)) result.Add(factory);
            return result.OrderBy(b => b.Index).ToList();
        }

        /// <summary>
        /// A clean draft holding a map that was sent to the mouse, together with
        /// the editable macro steps. Used to resume editing in a later session.
        /// </summary>
        public static ProfileDocument CreateAppliedDraft(string name, IEnumerable<ButtonMapping> mappings, MacroDraft macro)
        {
            ProfileDocument draft = CreateButtonDraft(name);
            foreach (ButtonMapping mapping in mappings)
            {
                draft.Set("Key" + mapping.Index + "Name", mapping.Name);
                draft.Set("Key" + mapping.Index + "Value", mapping.Value);
            }
            if (macro != null) macro.Save(draft);
            draft.IsDirty = false;
            return draft;
        }

        public IList<MacroSummary> Macros()
        {
            // Repeated MacroActionNum/AllAction keys belong to the preceding KeyN
            // block. A normal INI dictionary would silently discard these blocks.
            List<MacroSummary> result = new List<MacroSummary>();
            MacroSummary current = null;
            bool inSettings = false;
            foreach (string raw in lines)
            {
                string line = raw.TrimStart();
                if (line.StartsWith("["))
                {
                    inSettings = line.Trim().Equals("[Setting]", StringComparison.OrdinalIgnoreCase);
                    current = null;
                }
                if (!inSettings) continue;
                Match match = Regex.Match(line, "^Key([0-9]+)Name=(.*)$", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    int index;
                    // The file is untrusted; an oversized or unsupported key
                    // index is preserved in the file but never becomes a UI row.
                    current = null;
                    if (int.TryParse(match.Groups[1].Value, out index) && index >= 0 && index < 16)
                    {
                        current = new MacroSummary { Button = index, ButtonName = match.Groups[2].Value };
                        result.Add(current);
                    }
                }
                else if (current != null && line.StartsWith("MacroActionNum=")) { int count; if (int.TryParse(line.Substring(15), out count)) current.ActionCount = count; }
                else if (current != null && line.StartsWith("AllAction=")) current.HasData = line.Substring(10).Any(c => c != '0');
                else if (current != null && line.StartsWith("MacroKey" + current.Button + "Name=")) current.Name = line.Substring(line.IndexOf('=') + 1);
            }
            return result;
        }

        public string Text
        {
            get
            {
                StringBuilder text = new StringBuilder();
                for (int i = 0; i < lines.Count; i++) { text.Append(lines[i]); text.Append(endings[i]); }
                return text.ToString();
            }
        }

        public void SaveAs(string path)
        {
            // Export a copy only. Original configuration files remain a recovery path.
            string destination = Path.GetFullPath(path);
            if (SourcePath != null && string.Equals(destination, SourcePath, StringComparison.OrdinalIgnoreCase))
                throw new IOException("請另存新檔，保留來源設定檔作為備份。");
            byte[] preamble = encoding.GetPreamble();
            byte[] body = encoding.GetBytes(Text);
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write)) { stream.Write(preamble, 0, preamble.Length); stream.Write(body, 0, body.Length); }
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            IsDirty = false;
        }
    }

    public sealed class ButtonMapping
    {
        public int Index { get; private set; }
        public string Name { get; private set; }
        public string Value { get; private set; }
        public ButtonMapping(int index, string name, string value) { Index = index; Name = name; Value = value; }
    }

    public sealed class MacroSummary
    {
        public int Button { get; set; }
        public string ButtonName { get; set; }
        public string Name { get; set; }
        public int ActionCount { get; set; }
        public bool HasData { get; set; }
    }
}
