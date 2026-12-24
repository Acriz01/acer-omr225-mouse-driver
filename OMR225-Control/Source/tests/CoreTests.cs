using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Omr225.Core;
using Omr225.Windows;

namespace Omr225.Tests
{
    /// <summary>
    /// Dependency-free regression runner. These tests use temporary profile files
    /// and synthetic device paths only; they never open or write a HID device.
    /// </summary>
    public static class CoreTests
    {
        private static string temporaryDirectory;
        private static int passed;
        private static int failed;

        public static int Main(string[] args)
        {
            // A caller may supply a writable workspace directory when a managed
            // environment permits creation but denies rename in the system TEMP.
            string temporaryRoot = args.Length == 0 ? Path.GetTempPath() : Path.GetFullPath(args[0]);
            temporaryDirectory = Path.Combine(temporaryRoot, "omr225-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryDirectory);
            try
            {
                Run("UTF-16 LE profile roundtrip preserves all bytes", delegate { Roundtrip(new UnicodeEncoding(false, true), "\r\n", true); });
                Run("UTF-16 BE profile roundtrip preserves all bytes", delegate { Roundtrip(new UnicodeEncoding(true, true), "\n", false); });
                Run("UTF-8 BOM profile roundtrip preserves all bytes", delegate { Roundtrip(new UTF8Encoding(true), "\r\n", false); });
                Run("UTF-8 without BOM stays without BOM", delegate { Roundtrip(new UTF8Encoding(false), "\n", true); });
                Run("Mixed CRLF, LF and CR delimiters remain byte-stable", MixedNewlines);
                Run("Edits preserve unknown settings and both macro blocks", EditPreservesOpaqueData);
                Run("Duplicate macro keys remain attached to each button", MacroBlocks);
                Run("Editable macro steps roundtrip while preserving OEM blocks", MacroDraftRoundtrip);
                Run("Invalid macro drafts are rejected without altering the profile", RejectInvalidMacroDraft);
                Run("Malformed macro indices and foreign sections cannot change summaries", MacroIndexAndSectionIsolation);
                Run("Setting insertion cannot leak into the next section", SectionIsolation);
                Run("Setting lookup matches complete key names", ExactSettingKey);
                Run("Dirty flag tracks changes and successful export", DirtyState);
                Run("Original source file cannot be overwritten", ProtectSource);
                Run("Missing Setting section is rejected", RejectWrongFormat);
                Run("Invalid UTF-8 is rejected", RejectInvalidEncoding);
                Run("Oversized profile is rejected", RejectOversized);
                Run("Key and value line injection is rejected", RejectInjection);
                Run("Null and terminal-newline keys cannot alter the profile", RejectNullAndTrailingKeyNewline);
                Run("Known OMR225 paths are accepted", AcceptOmr225);
                Run("Logitech G502 and other identities are rejected", RejectOtherMice);
                Run("Malformed or embedded identity strings are rejected", RejectSpoofedPaths);
                Run("Trailing newline and duplicate HID qualifiers are rejected", RejectPathSuffixAndDuplicateQualifiers);
                Run("Windows x64 HID interop structures match native sizes", NativeStructureSizes);
                Run("1000 Hz sequence zero has the recovered exact wire frame", PollingGoldenFrame);
                Run("Lighting frame preserves the original nibble order and 33-byte wire length", LightingGoldenFrame);
                Run("New button draft exports and encodes all nine OEM assignments in wire order", ButtonDraftRoundtrip);
                Run("Six-button OEM files gain factory defaults without being modified", CompleteSixButtonProfile);
                Run("An applied map and its macro survive a save and reload", AppliedDraftRoundtrip);
                Run("Keypad operators, menu and Print Screen have HID usages", KeypadUsages);
                Run("Macro event count matches the encoder at the 125-event limit", MacroEventLimit);
                Run("A late acknowledgement is read again without resending", AcknowledgementRetry);
                Run("Captured keyboard shortcuts use the OEM keyboard action format", KeyboardShortcutEncoding);
                Run("Button settings permit known media actions only", MediaButtonAllowlist);
                Run("Onboard Ctrl+C emits the recovered initialization and data frames", OnboardMacroGoldenFrames);
                Run("Onboard macro pages split the event stream and wrap the sequence", OnboardMacroPaging);
                Run("Onboard macro validation rejects incomplete or unsupported sequences", RejectInvalidOnboardMacro);
                Run("All four allowed polling rates use their recovered intervals", PollingRates);
                Run("Unsupported polling rates are rejected before transport", RejectPollingRates);
                Run("Checksum excludes itself, wraps, and detects changed payload", SettingsChecksum);
                Run("Online query uses report 05 and validates its signature", OnlineStatus);
                Run("Runtime report 04 validates bounded metadata", RuntimeStatus);
                Run("Encoded DPI pages preserve words and sequence rollover", EncodedDpiPages);
                Run("DPI page builder rejects wrong counts and inactive slots", RejectInvalidDpiPages);
                Console.WriteLine("\n{0} passed; {1} failed.", passed, failed);
                return failed == 0 ? 0 : 1;
            }
            finally
            {
                // Only this runner creates this GUID-named directory. Delete
                // its direct files, without a recursive traversal or shell call.
                foreach (string file in Directory.GetFiles(temporaryDirectory)) File.Delete(file);
                Directory.Delete(temporaryDirectory, false);
            }
        }

        private static void Run(string name, Action test)
        {
            try { test(); passed++; Console.WriteLine("PASS  " + name); }
            catch (Exception error) { failed++; Console.WriteLine("FAIL  " + name + "\n      " + error.GetType().Name + ": " + error.Message); }
        }

        private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
        private static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception(message + ": expected " + expected + ", got " + actual);
        }

        private static void Throws<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception("Expected " + typeof(T).Name);
        }

        private static string FilePath(string name) { return Path.Combine(temporaryDirectory, name); }
        private static string Write(string name, string text, Encoding encoding)
        {
            string path = FilePath(name);
            File.WriteAllText(path, text, encoding);
            return path;
        }

        private static string Fixture(string newline)
        {
            // Deliberately synthetic: no vendor binary or user macro is bundled.
            return string.Join(newline, new[] {
                "[Setting]", "ProfileName=測試 profile", "UnknownFutureField=keep|AA|BB", "\tXYSetting1Value=08",
                "Key0Name=左鍵", "\tKey0Value=100100", "\tMacroKey0Name=第一組", "\t\tMacroActionNum=2", "\t\tAllAction=410003AC4180032F",
                "Key1Name=右鍵", "\tKey1Value=100200", "\tMacroKey1Name=第二組", "\t\tMacroActionNum=0", "\t\tAllAction=00000000",
                "[FutureSection]", "ProfileName=keep separate", "Opaque=0xCAFE"
            });
        }

        private static void Roundtrip(Encoding encoding, string newline, bool trailingNewline)
        {
            string unique = Guid.NewGuid().ToString("N");
            string source = Write(unique + ".psf", Fixture(newline) + (trailingNewline ? newline : ""), encoding);
            string destination = FilePath(unique + "-copy.psf");
            ProfileDocument.Load(source).SaveAs(destination);
            Assert(File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(destination)), "An untouched export must preserve encoding, BOM, line endings, indentation, and final newline.");
        }

        private static void EditPreservesOpaqueData()
        {
            string source = Write("edit-source.psf", Fixture("\r\n") + "\r\n", Encoding.Unicode);
            ProfileDocument document = ProfileDocument.Load(source);
            document.Set("ProfileName", "新名稱");
            string expected = Fixture("\r\n").Replace("ProfileName=測試 profile", "ProfileName=新名稱") + "\r\n";
            Equal(expected, document.Text, "Changing one known field must preserve every other character");
            string destination = FilePath("edit-output.psf");
            document.SaveAs(destination);
            Equal(expected, File.ReadAllText(destination, Encoding.Unicode), "Exported edit");
            Equal("測試 profile", ProfileDocument.Load(source).Name, "Source must remain unchanged");
        }

        private static void MixedNewlines()
        {
            string text = "[Setting]\r\nProfileName=mixed\nUnknown=one\rKey0Name=left\r\nKey0Value=100100";
            string source = Write("mixed.psf", text, Encoding.Unicode);
            ProfileDocument document = ProfileDocument.Load(source);
            string destination = FilePath("mixed-copy.psf");
            document.SaveAs(destination);
            Assert(File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(destination)), "Untouched mixed delimiters must roundtrip");
            document.Set("ProfileName", "edited");
            Equal(text.Replace("ProfileName=mixed", "ProfileName=edited"), document.Text, "Editing one field must retain all delimiters");
        }

        private static void MacroBlocks()
        {
            ProfileDocument document = ProfileDocument.Load(Write("macros.psf", Fixture("\n"), new UTF8Encoding(false)));
            IList<MacroSummary> macros = document.Macros();
            Equal(2, macros.Count, "Both button blocks must survive");
            Equal(2, macros[0].ActionCount, "First block action count");
            Equal(0, macros[1].ActionCount, "Second block action count");
            Equal("第一組", macros[0].Name, "First macro name");
            Equal("第二組", macros[1].Name, "Second macro name");
            Assert(macros[0].HasData && !macros[1].HasData, "Opaque data presence must be evaluated per block");
            IList<ButtonMapping> buttons = document.Buttons();
            Equal(2, buttons.Count, "Button count");
            Equal("100100", buttons[0].Value, "First mapping");
            Equal("100200", buttons[1].Value, "Second mapping");
        }

        private static void MacroDraftRoundtrip()
        {
            const string key = "Omr225ControlMacroV1";
            string fixture = Fixture("\r\n");
            ProfileDocument document = ProfileDocument.Load(Write("macro-draft-source.psf", fixture, Encoding.Unicode));
            MacroDraft draft = MacroDraft.Load(document);
            Equal(0, draft.Steps.Count, "An OEM-only file has no editable draft");
            draft.Save(document);
            Assert(!document.IsDirty, "Saving an absent draft is a no-op");
            draft.Steps.Add(new MacroStep(1, 6, 100));
            draft.Steps.Add(new MacroStep(0, 0x28, MacroStep.MaxDelayMilliseconds));
            draft.Save(document);
            string expected = fixture.Replace("[FutureSection]", key + "=01,06,100;00,28,4095\r\n[FutureSection]");
            Equal(expected, document.Text, "Only the editable draft line should be added");
            string destination = FilePath("macro-draft-export.psf");
            document.SaveAs(destination);
            ProfileDocument exported = ProfileDocument.Load(destination);
            MacroDraft reloaded = MacroDraft.Load(exported);
            Equal(2, reloaded.Steps.Count, "Both draft steps were restored");
            Equal((byte)1, reloaded.Steps[0].ModifierMask, "Ctrl modifier");
            Equal((byte)6, reloaded.Steps[0].KeyUsage, "C key");
            Equal(100, reloaded.Steps[0].DelayAfterMilliseconds, "Delay after Ctrl+C");
            Equal(MacroStep.MaxDelayMilliseconds, reloaded.Steps[1].DelayAfterMilliseconds, "Maximum delay");
            reloaded.Steps.Clear();
            reloaded.Save(exported);
            Equal(0, MacroDraft.Load(exported).Steps.Count, "The user can clear the draft");
            Assert(exported.Macros()[0].HasData, "Clearing the draft leaves the OEM macro intact");
        }

        private static void RejectInvalidMacroDraft()
        {
            const string key = "Omr225ControlMacroV1";
            ProfileDocument document = ProfileDocument.CreateEmpty();
            document.Set(key, "01,06,4096");
            Throws<InvalidDataException>(() => MacroDraft.Load(document));
            Throws<ArgumentOutOfRangeException>(() => new MacroStep(1, 6, -1));
            Throws<ArgumentOutOfRangeException>(() => new MacroStep(0, 0xe0, 0));
            var draft = new MacroDraft();
            draft.Steps.Add(null);
            Throws<InvalidOperationException>(() => draft.Save(document));
            draft.Steps.Clear();
            for (int index = 0; index <= MacroDraft.MaxSteps; index++) draft.Steps.Add(new MacroStep(0, 6, 0));
            Throws<InvalidOperationException>(() => draft.Save(document));
            Equal("01,06,4096", document.Get(key, ""), "Rejected updates leave the original value intact");
        }

        private static void SectionIsolation()
        {
            ProfileDocument document = ProfileDocument.Load(Write("sections.psf", Fixture("\n"), Encoding.Unicode));
            document.Set("PollingRateName", "500HZ");
            int field = document.Text.IndexOf("PollingRateName=500HZ", StringComparison.Ordinal);
            int section = document.Text.IndexOf("[FutureSection]", StringComparison.Ordinal);
            Assert(field >= 0 && field < section, "New settings must be inserted inside [Setting]");
            Equal("測試 profile", document.Name, "Another section must not override a setting");
        }

        private static void MacroIndexAndSectionIsolation()
        {
            string text = string.Join("\n", new[] {
                "[OtherBefore]", "Key9Name=foreign before", "MacroActionNum=99", "AllAction=0000",
                "[Setting]", "Key0Name=left", "MacroActionNum=2", "AllAction=4100",
                "Key999999999999999999999Name=oversized", "MacroActionNum=91", "AllAction=0000",
                "Key16Name=unsupported", "MacroActionNum=92", "AllAction=0000",
                "Key15Name=last supported", "MacroActionNum=1", "AllAction=4200",
                "[OtherAfter]", "MacroActionNum=999", "AllAction=0000", "Key1Name=foreign after", "MacroActionNum=999"
            });
            ProfileDocument document = ProfileDocument.Load(Write("macro-isolation.psf", text, Encoding.Unicode));
            IList<MacroSummary> macros = document.Macros();
            Equal(2, macros.Count, "Only supported keys inside Setting may become rows");
            Equal(0, macros[0].Button, "First supported button");
            Equal(2, macros[0].ActionCount, "Invalid subsequent indices must not replace the first summary");
            Assert(macros[0].HasData, "Invalid key blocks must not replace the first data flag");
            Equal(15, macros[1].Button, "Highest supported button remains valid");
            Equal(1, macros[1].ActionCount, "A foreign section cannot modify the last summary");
            Assert(macros[1].HasData, "A foreign section cannot replace the last data flag");
            Equal(text, document.Text, "Unknown and malformed records are retained, not deleted");
            Assert(!document.IsDirty, "Reading summaries is not an edit");
        }

        private static void ExactSettingKey()
        {
            ProfileDocument document = ProfileDocument.Load(Write("keys.psf", "[Setting]\nKey0NameExtra=wrong\nKey0Name=right\n", Encoding.Unicode));
            Equal("right", document.Get("Key0Name", "missing"), "Prefix must not count as a match");
            Equal("fallback", document.Get("Key0", "fallback"), "Partial key must not count");
        }

        private static void DirtyState()
        {
            ProfileDocument document = ProfileDocument.Load(Write("dirty.psf", "[Setting]\nProfileName=one\n", Encoding.Unicode));
            Assert(!document.IsDirty, "Loaded profile starts clean");
            document.Set("ProfileName", "one");
            Assert(!document.IsDirty, "Setting the existing value is not an edit");
            document.Set("ProfileName", "two");
            Assert(document.IsDirty, "Changing a value marks an edit");
            document.SaveAs(FilePath("dirty-copy.psf"));
            Assert(!document.IsDirty, "A successful export clears the pending file edit");
        }

        private static void ProtectSource()
        {
            string source = Write("protected.psf", Fixture("\n"), Encoding.Unicode);
            byte[] before = File.ReadAllBytes(source);
            ProfileDocument document = ProfileDocument.Load(source);
            document.Set("ProfileName", "changed");
            Throws<IOException>(delegate { document.SaveAs(source); });
            Assert(before.SequenceEqual(File.ReadAllBytes(source)), "Rejected overwrite must not touch the file");
            Assert(document.IsDirty, "Rejected export must not discard pending edits");
        }

        private static void RejectWrongFormat()
        {
            string source = Write("not-psf.psf", "[Other]\nProfileName=wrong\n", Encoding.Unicode);
            Throws<InvalidDataException>(delegate { ProfileDocument.Load(source); });
        }

        private static void RejectInvalidEncoding()
        {
            string source = FilePath("invalid-utf8.psf");
            File.WriteAllBytes(source, new byte[] { 0xff, 0xff, 0x80 });
            Throws<DecoderFallbackException>(delegate { ProfileDocument.Load(source); });
        }

        private static void RejectOversized()
        {
            string source = FilePath("oversized.psf");
            using (FileStream file = File.Create(source)) file.SetLength(4 * 1024 * 1024 + 1);
            Throws<InvalidDataException>(delegate { ProfileDocument.Load(source); });
        }

        private static void RejectInjection()
        {
            ProfileDocument document = ProfileDocument.CreateEmpty();
            Throws<ArgumentException>(delegate { document.Set("ProfileName", "one\nKey0Value=bad"); });
            Throws<ArgumentException>(delegate { document.Set("ProfileName", "one\rKey0Value=bad"); });
            Throws<ArgumentException>(delegate { document.Set("ProfileName", "one\0bad"); });
            Throws<ArgumentException>(delegate { document.Set("Bad=Key", "value"); });
            Throws<ArgumentException>(delegate { document.Set("Bad\nKey", "value"); });
            Assert(!document.IsDirty, "Rejected edits must not change the document");
        }

        private static void AcceptOmr225()
        {
            Assert(DeviceIdentity.IsOmr225Path(@"\\?\hid#vid_04f3&pid_026e&mi_01&col04#a&123&0&0003#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "Expected OMR225 HID path");
            Assert(DeviceIdentity.IsOmr225Path(@"\\?\HID#VID_04F3&PID_026E&MI_00#a&123&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "Identity matching must be case insensitive");
        }

        private static void RejectNullAndTrailingKeyNewline()
        {
            ProfileDocument document = ProfileDocument.CreateEmpty();
            string before = document.Text;
            Throws<ArgumentException>(delegate { document.Set("BadKey\n", "value"); });
            Throws<ArgumentException>(delegate { document.Set("BadKey\r\n", "value"); });
            Throws<ArgumentException>(delegate { document.Set(null, "value"); });
            Throws<ArgumentException>(delegate { document.Set("ProfileName", null); });
            Equal(before, document.Text, "Rejected terminal delimiters and null arguments must not change text");
            Assert(!document.IsDirty, "Rejected arguments must not mark an edit");
        }

        private static void RejectOtherMice()
        {
            Assert(!DeviceIdentity.IsOmr225Path(@"\\?\hid#vid_046d&pid_c08b&mi_00#example#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "G502 must be excluded before CreateFile");
            Assert(!DeviceIdentity.IsOmr225Path(@"\\?\hid#vid_04f3&pid_026f&mi_01#example#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "Unverified receiver PID must not be accepted as the wired model");
            Assert(!DeviceIdentity.IsOmr225Path(@"\\?\hid#vid_3554&pid_fa09&mi_01#example#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "Another HID mouse must be excluded");
        }

        private static void RejectSpoofedPaths()
        {
            foreach (string path in new[] {
                null, "", "vid_04f3&pid_026e", @"C:\vid_04f3&pid_026e.txt",
                @"\\?\hid#vid_046d&pid_c08b#vid_04f3&pid_026e#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"\\?\hid#vid_04f30&pid_026e#example#{4d1e55b2-f16f-11cf-88cb-001111000030}",
                @"\\?\hid#vid_04f3&pid_026e0#example#{4d1e55b2-f16f-11cf-88cb-001111000030}"
            }) Assert(!DeviceIdentity.IsOmr225Path(path), "Malformed or spoofed path accepted: " + path);
        }

        private static void RejectPathSuffixAndDuplicateQualifiers()
        {
            string prefix = @"\\?\hid#vid_04f3&pid_026e";
            string tail = @"#instance#{4d1e55b2-f16f-11cf-88cb-001111000030}";
            Assert(!DeviceIdentity.IsOmr225Path(prefix + "&mi_00" + tail + "\n"), "A final newline cannot be ignored by an end anchor");
            Assert(!DeviceIdentity.IsOmr225Path(prefix + "&mi_00&mi_01" + tail), "Duplicate MI qualifiers are ambiguous");
            Assert(!DeviceIdentity.IsOmr225Path(prefix + "&mi_01&col04&col05" + tail), "Duplicate collection qualifiers are ambiguous");
            Assert(!DeviceIdentity.IsOmr225Path(prefix + "&mi_01#bad\ninstance#{4d1e55b2-f16f-11cf-88cb-001111000030}"), "An embedded newline cannot be part of an instance");
        }

        private static void ButtonDraftRoundtrip()
        {
            var draft = ProfileDocument.CreateButtonDraft("Nouveau profil");
            Equal(false, draft.IsDirty, "Initial draft is clean");
            string path = FilePath("button-draft.psf");
            draft.SaveAs(path);
            Equal("Nouveau profil", ProfileDocument.Load(path).Name, "The exported draft uses its localized name");
            var mappings = ProfileDocument.Load(path).Buttons();
            byte[] expected = {
                0x10, 1, 0, 0x10, 2, 0, 0x10, 4, 0, 0x10, 8, 0, 0x10, 16, 0,
                0x40, 2, 0, 0x40, 3, 0, 0x60, 6, 0, 0x60, 7, 0
            };
            byte[] frame = ButtonProtocol.CreateWrite(mappings, 0);
            Equal((byte)1, frame[1], "Button command");
            Equal(true, expected.SequenceEqual(frame.Skip(5)), "Nine action records");
            Equal(true, BekenProtocol.HasValidSettingsChecksum(frame), "Button checksum");
            mappings.RemoveAt(8);
            Equal(false, ButtonProtocol.CanApply(mappings), "Reject incomplete map");
            draft.Set("Key0Value", "000000");
            Equal(false, ButtonProtocol.CanApply(draft.Buttons()), "Keep the primary left click");
        }

        private static void CompleteSixButtonProfile()
        {
            string text = "[Setting]\r\nProfileName=OEM\r\nKey0Name=L\r\n\tKey0Value=100100\r\nKey1Name=R\r\n\tKey1Value=100200\r\n"
                + "Key2Name=M\r\n\tKey2Value=100400\r\nKey3Name=F\r\n\tKey3Value=700106\r\nKey4Name=B\r\n\tKey4Value=100800\r\n"
                + "Key5Name=DPI Loop\r\n\tKey5Value=400100\r\n";
            ProfileDocument document = ProfileDocument.Load(Write("six.psf", text, Encoding.Unicode));
            Assert(!ButtonProtocol.CanApply(document.Buttons()), "Six records alone are incomplete");
            IList<ButtonMapping> complete = document.CompleteButtons();
            Assert(ButtonProtocol.CanApply(complete), "The completed map can be sent");
            Assert(complete.Select(b => b.Index).SequenceEqual(Enumerable.Range(0, 9)), "All controls in UI order");
            Equal("700106", complete[3].Value, "Existing assignments win");
            Equal("400100", complete[5].Value, "The file's DPI assignment wins");
            Equal("400300", complete[6].Value, "Missing DPI- default");
            Equal("600700", complete[8].Value, "Missing tilt default");
            Equal(text, document.Text, "Completing the map must not edit the file");
            Assert(!document.IsDirty, "Completing the map is not an edit");
        }

        private static void AppliedDraftRoundtrip()
        {
            ProfileDocument source = ProfileDocument.CreateButtonDraft();
            source.Set("Key3Name", "Ctrl + C");
            source.Set("Key3Value", "700106");
            var macro = new MacroDraft();
            macro.Steps.Add(new MacroStep(1, 6, 250));
            string path = FilePath("last-applied.psf");
            // The second save must replace the first.
            ProfileDocument.CreateAppliedDraft("first", source.Buttons(), null).SaveAs(path);
            ProfileDocument.CreateAppliedDraft("second", source.Buttons(), macro).SaveAs(path);
            ProfileDocument saved = ProfileDocument.Load(path);
            ProfileDocument restored = ProfileDocument.CreateAppliedDraft("new", saved.Buttons(), MacroDraft.Load(saved));
            Equal("700106", restored.Buttons()[3].Value, "Applied assignment");
            Equal("Ctrl + C", restored.Buttons()[3].Name, "Applied assignment name");
            Equal(250, MacroDraft.Load(restored).Steps.Single().DelayAfterMilliseconds, "Macro step");
            Assert(!restored.IsDirty && restored.SourcePath == null, "The restored map is a clean, unsaved draft");
        }

        private static void KeypadUsages()
        {
            int[] keys = { 0x6a, 0x6b, 0x6d, 0x6e, 0x6f, 0x5d, 0x2c };
            byte[] usages = { 0x55, 0x57, 0x56, 0x63, 0x54, 0x65, 0x46 };
            for (int i = 0; i < keys.Length; i++)
            {
                byte usage;
                Assert(KeyboardProtocol.TryGetUsage(keys[i], out usage), "Supported key " + keys[i].ToString("X2"));
                Equal(usages[i], usage, "HID usage");
                Assert(KeyboardProtocol.IsShortcutAction(KeyboardProtocol.Encode(0, usage)), "Usable as a button action");
            }
        }

        private static void MacroEventLimit()
        {
            foreach (byte modifiers in new byte[] { 0, 1, 3, 7, 0xff })
                for (int count = 1; count <= MacroDraft.MaxSteps; count++)
                {
                    MacroStep[] steps = Enumerable.Repeat(new MacroStep(modifiers, 6, 0), count).ToArray();
                    bool fits = OnboardMacroProtocol.CountEvents(steps) <= OnboardMacroProtocol.MaxEvents;
                    if (fits) OnboardMacroProtocol.CreateUpload(steps, 0);
                    else Throws<ArgumentException>(() => OnboardMacroProtocol.CreateUpload(steps, 0));
                }
        }

        private static void AcknowledgementRetry()
        {
            var ready = new byte[32]; ready[0] = 6; ready[1] = 1;
            var busy = new byte[32]; busy[0] = 6;
            int reads = 0, waits = 0;
            Assert(BekenProtocol.WaitForAcknowledgement(() => ++reads == 1 ? null : reads == 2 ? busy : ready, () => waits++, 4), "The third read succeeds");
            Equal(3, reads, "Stop reading after the acknowledgement");
            Equal(3, waits, "Wait before every read");
            reads = 0;
            Assert(!BekenProtocol.WaitForAcknowledgement(() => { reads++; return busy; }, () => { }, 4), "A silent mouse is not confirmed");
            Equal(4, reads, "Bounded attempts");
        }

        private static void KeyboardShortcutEncoding()
        {
            byte usage;
            Assert(KeyboardProtocol.TryGetUsage(0x43, out usage), "Windows C key");
            Equal("700106", KeyboardProtocol.Encode(1, usage), "Ctrl+C");
            Assert(KeyboardProtocol.TryGetUsage(0x58, out usage), "Windows X key");
            Equal("70011B", KeyboardProtocol.Encode(1, usage), "Ctrl+X");
            Assert(KeyboardProtocol.TryGetUsage(0x56, out usage), "Windows V key");
            Equal("700119", KeyboardProtocol.Encode(1, usage), "Ctrl+V");
            Assert(KeyboardProtocol.TryGetUsage(0x53, out usage), "Windows S key");
            Equal("700A16", KeyboardProtocol.Encode(0x0a, usage), "Win+Shift+S");
            Assert(KeyboardProtocol.TryGetUsage(0x24, out usage), "Windows Home key");
            Equal("70004A", KeyboardProtocol.Encode(0, usage), "Home");
            Assert(KeyboardProtocol.TryGetUsage(0x23, out usage), "Windows End key");
            Equal("70004D", KeyboardProtocol.Encode(0, usage), "End");
            Assert(!KeyboardProtocol.TryGetUsage(0x11, out usage), "A modifier alone is not a captured key");
            Throws<ArgumentOutOfRangeException>(() => KeyboardProtocol.Encode(1, 0xe0));

            ProfileDocument document = ProfileDocument.CreateButtonDraft();
            document.Set("Key3Value", "700106");
            byte[] frame = ButtonProtocol.CreateWrite(document.Buttons(), 0);
            Assert(new byte[] { 0x70, 0x01, 0x06 }.SequenceEqual(frame.Skip(17).Take(3)), "Ctrl+C occupies the forward button's wire slot");
            document.Set("Key3Value", "7001E0");
            Assert(!ButtonProtocol.CanApply(document.Buttons()), "An unsupported imported keyboard usage cannot reach transport");
        }

        private static void MediaButtonAllowlist()
        {
            ProfileDocument document = ProfileDocument.CreateButtonDraft();
            byte[] mediaUsages = { 0xe9, 0xea, 0xe2, 0xcd, 0xb5, 0xb6, 0xb7 };
            foreach (byte usage in mediaUsages)
            {
                document.Set("Key8Value", "80" + usage.ToString("X2") + "00");
                byte[] frame = ButtonProtocol.CreateWrite(document.Buttons(), 0);
                Assert(new byte[] { 0x80, usage, 0x00 }.SequenceEqual(frame.Skip(29)), "Media action wire slot and usage");
            }
            foreach (string unsupported in new[] { "80FF00", "80E901", "80E90000" })
            {
                document.Set("Key8Value", unsupported);
                Assert(!ButtonProtocol.CanApply(document.Buttons()), "Unsupported media code " + unsupported);
            }
        }

        private static void OnboardMacroGoldenFrames()
        {
            IList<byte[]> frames = OnboardMacroProtocol.CreateUpload(new[] { new MacroStep(1, 6, 300) }, 255);
            Equal(2, frames.Count, "Initialization followed by one data page");
            byte[] initialization = new byte[32];
            byte[] initializationHeader = { 0x06, 0x11, 0xff, 0x01, 0x16, 0xff };
            Array.Copy(initializationHeader, initialization, initializationHeader.Length);
            Assert(initialization.SequenceEqual(frames[0]), "Macro-area initialization frame");
            byte[] data = new byte[32];
            byte[] dataPrefix = { 0x06, 0x10, 0x00, 0x01, 0xff, 0x0d, 0x00,
                0x20, 0x00, 0x01, 0x30, 0x00, 0x06, 0xb0, 0x00, 0x06, 0xa1, 0x2c, 0x01 };
            Array.Copy(dataPrefix, data, dataPrefix.Length);
            Assert(data.SequenceEqual(frames[1]), "Ctrl down, C down, C up, Ctrl up with 300 ms delay");
        }

        private static void OnboardMacroPaging()
        {
            var step = new MacroStep(0, 6, 1);
            IList<byte[]> frames = OnboardMacroProtocol.CreateUpload(Enumerable.Repeat(step, 5).ToArray(), 254);
            Equal(3, frames.Count, "Thirty event bytes need two data pages");
            Equal((byte)0xff, frames[1][2], "First page sequence");
            Equal((byte)0x00, frames[2][2], "Second page sequence wraps");
            Equal((byte)0x02, frames[1][3], "First of two pages");
            Equal((byte)0x12, frames[2][3], "Second of two pages");
            Equal((byte)26, frames[1][5], "Full page count includes slot");
            Equal((byte)6, frames[2][5], "Final page count includes slot");
            var expectedEvents = Enumerable.Repeat(new byte[] { 0x30, 0, 6, 0xb0, 1, 6 }, 5).SelectMany(bytes => bytes);
            var actualEvents = frames[1].Skip(7).Concat(frames[2].Skip(7).Take(5));
            Assert(expectedEvents.SequenceEqual(actualEvents), "A chunk boundary may split an event without changing its bytes");
            Assert(frames.All(BekenProtocol.HasValidSettingsChecksum), "Every macro frame has a valid checksum");
        }

        private static void RejectInvalidOnboardMacro()
        {
            Throws<ArgumentNullException>(() => OnboardMacroProtocol.CreateUpload(null, 0));
            Throws<ArgumentOutOfRangeException>(() => OnboardMacroProtocol.CreateUpload(new MacroStep[0], 0));
            Throws<ArgumentException>(() => OnboardMacroProtocol.CreateUpload(new MacroStep[] { null }, 0));
            Throws<ArgumentException>(() => OnboardMacroProtocol.CreateUpload(new[] { new MacroStep(0, 0xdf, 0) }, 0));
            var allModifiers = new MacroStep(0xff, 6, 0);
            Throws<ArgumentException>(() => OnboardMacroProtocol.CreateUpload(Enumerable.Repeat(allModifiers, 7).ToArray(), 0));
        }

        private static void LightingGoldenFrame()
        {
            byte[] expected = new byte[33];
            byte[] header = { 0x06, 0x06, 0x01, 0x01, 0x41, 0x00, 0x01, 0x32 };
            Array.Copy(header, expected, header.Length);
            Equal(true, expected.SequenceEqual(LightingProtocol.CreateWrite(1, 3, 2, 1)), "Lighting packet");
            Throws<ArgumentOutOfRangeException>(() => LightingProtocol.CreateWrite(1, 16, 2, 1));
            Equal((byte)3, LightingProtocol.CreateWrite(LightingProtocol.Steady, 4, 1, 0)[6], "Steady mode");
            Equal((byte)2, LightingProtocol.CreateWrite(LightingProtocol.Breathing, 1, 3, 0)[6], "Breathing mode");
            foreach (byte mode in new byte[] { 4, 5, 6, 7 })
                Equal(mode, LightingProtocol.CreateWrite(mode, 2, 2, 0)[6], "Original popup mode");
            Throws<ArgumentOutOfRangeException>(() => LightingProtocol.CreateWrite(8, 2, 2, 0));
            byte[] palette = LightingProtocol.CreateUniformDpiPaletteWrite(0x12, 0x34, 0x56, 2);
            Equal(32, palette.Length, "Palette length");
            Equal((byte)3, palette[1], "Palette command");
            Equal((byte)0xec, palette[4], "Palette checksum");
            for (int slot = 0; slot < 8; slot++)
                Equal(true, new byte[] { 0x12, 0x34, 0x56 }.SequenceEqual(palette.Skip(5 + slot * 3).Take(3)), "Slot color");
        }

        private static void PollingGoldenFrame()
        {
            byte[] expected = new byte[32];
            expected[0] = 0x06; expected[1] = 0x04; expected[2] = 0x00;
            expected[3] = 0x01; expected[4] = 0x0c; expected[5] = 0x01;
            Assert(expected.SequenceEqual(BekenProtocol.CreatePollingRateWrite(1000, 0)), "The full recovered 1000 Hz fixture must match, including zero padding");
        }

        private static void NativeStructureSizes()
        {
            // Only managed layout inspection: no native API or hardware handle.
            Equal(8, IntPtr.Size, "The current Windows build targets x64");
            Equal(64, Marshal.SizeOf(typeof(NativeMethods.HidCaps)), "HIDP_CAPS layout");
            Equal(72, Marshal.SizeOf(typeof(NativeMethods.HidValueCaps)), "HIDP_VALUE_CAPS layout");
            Equal(72, Marshal.SizeOf(typeof(NativeMethods.HidButtonCaps)), "HIDP_BUTTON_CAPS layout");
            Equal(12, Marshal.SizeOf(typeof(NativeMethods.HidAttributes)), "HIDD_ATTRIBUTES trailing alignment");
            Equal(32, Marshal.SizeOf(typeof(NativeMethods.DeviceInterfaceData)), "SP_DEVICE_INTERFACE_DATA x64 layout");
        }

        private static void PollingRates()
        {
            int[] rates = { 125, 250, 500, 1000 };
            byte[] intervals = { 8, 4, 2, 1 };
            byte[] checksums = { 0x13, 0x0f, 0x0d, 0x0c };
            for (int i = 0; i < rates.Length; i++)
            {
                byte[] frame = BekenProtocol.CreatePollingRateWrite(rates[i], 0);
                Equal(32, frame.Length, "Polling report length");
                Equal(intervals[i], frame[5], "Recovered interval at " + rates[i] + " Hz");
                Equal(checksums[i], frame[4], "Golden checksum at " + rates[i] + " Hz");
                Assert(frame.Skip(6).All(value => value == 0), "Unused polling payload must remain zero");
            }
        }

        private static void RejectPollingRates()
        {
            foreach (int rate in new[] { int.MinValue, -1, 0, 124, 126, 999, 1001, 4000, 8000, int.MaxValue })
                Throws<ArgumentOutOfRangeException>(delegate { BekenProtocol.CreatePollingRateWrite(rate, 0); });
        }

        private static void SettingsChecksum()
        {
            byte[] frame = BekenProtocol.CreatePollingRateWrite(1000, 0);
            frame[4] = 0xff;
            Equal((byte)0x0c, BekenProtocol.ComputeSettingsChecksum(frame), "Stored checksum must be excluded from its own calculation");
            Assert(!BekenProtocol.HasValidSettingsChecksum(frame), "An incorrect checksum must fail");
            frame[4] = 0x0c; frame[5] = 2;
            Assert(!BekenProtocol.HasValidSettingsChecksum(frame), "Changing the payload without its checksum must fail");
            byte[] wrapped = BekenProtocol.CreatePollingRateWrite(1000, 255);
            Equal((byte)0x0b, wrapped[4], "The additive checksum must wrap modulo 256");
            Assert(BekenProtocol.HasValidSettingsChecksum(wrapped), "The wrapped frame must validate");
            wrapped[0] = 0x07;
            wrapped[4] = BekenProtocol.ComputeSettingsChecksum(wrapped);
            Assert(!BekenProtocol.HasValidSettingsChecksum(wrapped), "A valid sum does not authorize another report ID");
            Assert(!BekenProtocol.HasValidSettingsChecksum(null), "Null frame is invalid");
            Assert(!BekenProtocol.HasValidSettingsChecksum(new byte[31]), "Truncated frame is invalid");
            Throws<ArgumentException>(delegate { BekenProtocol.ComputeSettingsChecksum(new byte[33]); });
        }

        private static void OnlineStatus()
        {
            byte[] query = BekenProtocol.CreateOnlineStatusReadBuffer();
            Equal(32, query.Length, "Status query length");
            Equal((byte)0x05, query[0], "Online report ID");
            Assert(query.Skip(1).All(value => value == 0xff), "The recovered GET buffer uses FF padding");
            byte[] response = new byte[32];
            response[0] = 0x05; response[1] = 0x31; response[2] = 0x30; response[3] = 0x31; response[4] = 0x30; response[5] = 1;
            bool online;
            Assert(BekenProtocol.TryParseOnlineStatus(response, out online) && online, "Signed online response");
            response[5] = 0;
            Assert(BekenProtocol.TryParseOnlineStatus(response, out online) && !online, "Signed offline response");
            for (int i = 0; i < 5; i++)
            {
                byte[] mutated = (byte[])response.Clone(); mutated[i] ^= 1;
                Assert(!BekenProtocol.TryParseOnlineStatus(mutated, out online), "Signature byte " + i + " must be checked");
            }
            Assert(!BekenProtocol.TryParseOnlineStatus(response.Take(31).ToArray(), out online), "Truncated response");
            Assert(!BekenProtocol.TryParseOnlineStatus(new byte[33], out online), "Overlong response");
            Assert(!BekenProtocol.TryParseOnlineStatus(null, out online), "Null response");
        }

        private static void RuntimeStatus()
        {
            byte[] report = new byte[32];
            report[0] = 0x04; report[2] = 7; report[3] = 2; report[4] = 87; report[5] = 1; report[6] = 11; report[9] = 0x42;
            MouseRuntimeStatus status;
            Assert(BekenProtocol.TryParseRuntimeStatus(report, out status), "Valid runtime fixture");
            Equal(7, status.ActiveDpiIndex, "Active index"); Equal((int?)500, status.PollingRateHertz, "Recovered polling interval");
            Equal(87, status.BatteryPercent, "Reported battery"); Equal((byte)1, status.ChargingState, "Raw charging state");
            Equal((byte)11, status.LightingModeCode, "Raw lighting code"); Equal((byte)0x42, status.SensorCode, "Raw sensor code");
            report[3] = 7;
            Assert(BekenProtocol.TryParseRuntimeStatus(report, out status) && !status.PollingRateHertz.HasValue, "An unknown interval must not turn into an invented rate");
            report[5] = 2;
            Assert(BekenProtocol.TryParseRuntimeStatus(report, out status) && status.BatteryPercent == 100, "Original UI treats fully charged as 100 percent");
            report[2] = 8; Assert(!BekenProtocol.TryParseRuntimeStatus(report, out status), "Out-of-range active slot");
            report[2] = 0; report[4] = 101; Assert(!BekenProtocol.TryParseRuntimeStatus(report, out status), "Out-of-range battery");
            report[4] = 0; report[0] = 5; Assert(!BekenProtocol.TryParseRuntimeStatus(report, out status), "Another report ID cannot supply runtime metadata");
            Assert(!BekenProtocol.TryParseRuntimeStatus(new byte[31], out status), "Truncated runtime input");
            Assert(!BekenProtocol.TryParseRuntimeStatus(null, out status), "Null runtime input");
        }

        private static void EncodedDpiPages()
        {
            ushort[] x = { 0x0000, 0x0001, 0x00ff, 0x0100, 0x7fff, 0x8000, 0xff00, 0xffff };
            ushort[] y = x.Reverse().ToArray();
            byte[][] pages = BekenProtocol.CreateEncodedDpiWrites(7, 0x80, x, y, 255);
            Equal(2, pages.Length, "Two axis pages");
            byte[] expectedX = new byte[32];
            byte[] prefixX = { 0x06, 0x02, 0xff, 0x02, 0x8c, 0x07, 0x80, 0x00, 0x00, 0x01, 0x00, 0xff, 0x00, 0x00, 0x01, 0xff, 0x7f, 0x00, 0x80, 0x00, 0xff, 0xff, 0xff };
            Array.Copy(prefixX, expectedX, prefixX.Length);
            Assert(expectedX.SequenceEqual(pages[0]), "Golden encoded X page, little-endian words, overflow checksum, and padding");
            byte[] expectedY = new byte[32];
            byte[] prefixY = { 0x06, 0x02, 0x00, 0x12, 0x9d, 0x07, 0x80, 0xff, 0xff, 0x00, 0xff, 0x00, 0x80, 0xff, 0x7f, 0x00, 0x01, 0xff, 0x00, 0x01, 0x00, 0x00, 0x00 };
            Array.Copy(prefixY, expectedY, prefixY.Length);
            Assert(expectedY.SequenceEqual(pages[1]), "Golden Y page and sequence wrap from 255 to zero");
        }

        private static void RejectInvalidDpiPages()
        {
            ushort[] eight = new ushort[8];
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(0, 1, null, eight, 0); });
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(0, 1, eight, null, 0); });
            foreach (int length in new[] { 0, 7, 9 })
            {
                ushort[] wrong = new ushort[length];
                Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(0, 1, wrong, eight, 0); });
                Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(0, 1, eight, wrong, 0); });
            }
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(8, 0xff, eight, eight, 0); });
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(255, 0xff, eight, eight, 0); });
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(0, 0, eight, eight, 0); });
            Throws<ArgumentException>(delegate { BekenProtocol.CreateEncodedDpiWrites(7, 0x7f, eight, eight, 0); });
        }
    }
}
