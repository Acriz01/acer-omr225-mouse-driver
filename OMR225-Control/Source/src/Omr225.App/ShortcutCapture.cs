using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Omr225.Core;

namespace Omr225.App
{
    internal static class ShortcutCapture
    {
        public static Button Create(Action<byte, byte, string> captured, Action<string> status)
        {
            string label = UiLanguage.T("錄入鍵盤按鍵");
            var button = new Button { Content = label, Tag = Icons.Keyboard, HorizontalAlignment = HorizontalAlignment.Left };
            // An active IME would otherwise consume the keys before they are captured.
            InputMethod.SetIsInputMethodEnabled(button, false);
            bool listening = false;
            button.Click += delegate
            {
                listening = !listening;
                button.Content = listening ? UiLanguage.T("請按下按鍵或組合鍵…") : label;
                button.Focus();
            };
            button.LostKeyboardFocus += delegate { listening = false; button.Content = label; };
            Action<KeyEventArgs> capture = e =>
            {
                e.Handled = true;
                if (e.IsRepeat) return;
                Key key = ActualKey(e);
                if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift ||
                    key == Key.LeftAlt || key == Key.RightAlt || key == Key.LWin || key == Key.RWin) return;
                byte usage;
                if (!KeyboardProtocol.TryGetUsage(KeyInterop.VirtualKeyFromKey(key), out usage))
                {
                    status(UiLanguage.T("這個鍵目前無法錄入。"));
                    return;
                }
                byte modifiers = 0;
                ModifierKeys held = Keyboard.Modifiers;
                if ((held & ModifierKeys.Control) != 0) modifiers |= 1;
                if ((held & ModifierKeys.Shift) != 0) modifiers |= 2;
                if ((held & ModifierKeys.Alt) != 0) modifiers |= 4;
                if ((held & ModifierKeys.Windows) != 0) modifiers |= 8;
                listening = false;
                button.Content = label;
                captured(modifiers, usage, Describe(modifiers, usage));
            };
            button.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (listening) capture(e); };
            // Windows reports Print Screen only when the key is released.
            button.PreviewKeyUp += delegate(object sender, KeyEventArgs e)
            {
                if (listening && ActualKey(e) == Key.Snapshot) capture(e);
            };
            return button;
        }

        private static Key ActualKey(KeyEventArgs e)
        {
            if (e.Key == Key.ImeProcessed) return e.ImeProcessedKey;
            if (e.Key == Key.DeadCharProcessed) return e.DeadCharProcessedKey;
            return e.Key == Key.System ? e.SystemKey : e.Key;
        }

        public static string Describe(byte modifiers, byte usage)
        {
            var names = new List<string>();
            string[] modifierNames = { "Ctrl", "Shift", "Alt", "Win", "Right Ctrl", "Right Shift", "Right Alt", "Right Win" };
            for (int bit = 0; bit < modifierNames.Length; bit++)
                if ((modifiers & (1 << bit)) != 0) names.Add(modifierNames[bit]);

            string name = "HID " + usage.ToString("X2");
            for (int virtualKey = 0; virtualKey < 256; virtualKey++)
            {
                byte candidate;
                if (!KeyboardProtocol.TryGetUsage(virtualKey, out candidate) || candidate != usage) continue;
                name = KeyInterop.KeyFromVirtualKey(virtualKey).ToString();
                if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name.Substring(1);
                break;
            }
            names.Add(name);
            return string.Join(" + ", names);
        }
    }
}
