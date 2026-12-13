using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Slagwake
{
    /// <summary>Sensitivity, field of view, volume and invert rows, shared by the main menu and the pause menu.</summary>
    public static class SettingsPanel
    {
        public static void Fill(VisualElement list, Action changed)
        {
            list.Clear();
            Row(list, "Mouse sensitivity", 0.2f, 3f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v, v => v.ToString("0.00"), changed);
            Row(list, "Field of view", 70f, 110f, GameSettings.Fov, v => GameSettings.Fov = Mathf.Round(v), v => $"{v:0}°", changed);
            Row(list, "Volume", 0f, 1f, GameSettings.Volume, v => GameSettings.Volume = v, v => $"{v * 100f:0}%", changed);
            var row = new VisualElement();
            row.AddToClassList("setting");
            var label = new Label("Invert look");
            label.AddToClassList("setting-label");
            var toggle = new Toggle { value = GameSettings.InvertY };
            toggle.RegisterValueChangedCallback(e =>
            {
                GameSettings.InvertY = e.newValue;
                GameSettings.Save();
                changed?.Invoke();
            });
            row.Add(label);
            row.Add(toggle);
            list.Add(row);
        }

        static void Row(VisualElement list, string name, float min, float max, float value, Action<float> set, Func<float, string> format, Action changed)
        {
            var row = new VisualElement();
            row.AddToClassList("setting");
            var label = new Label(name);
            label.AddToClassList("setting-label");
            var slider = new Slider(min, max) { value = value };
            var shown = new Label(format(value));
            shown.AddToClassList("setting-value");
            slider.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                shown.text = format(e.newValue);
                GameSettings.Save();
                changed?.Invoke();
            });
            row.Add(label);
            row.Add(slider);
            row.Add(shown);
            list.Add(row);
        }
    }
}
