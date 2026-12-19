using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Webcore.Editor
{
    // Injects the Frame Cap UI directly into the Game View window
    [InitializeOnLoad]
    public static class FrameCapInjector
    {
        private const string KeyEnabled = "FrameCap_Enabled";
        private const string KeyRate = "FrameCap_Rate";
        private const string ContainerName = "FrameCapContainer";
        private const int DefaultRate = 60;

        static FrameCapInjector()
        {
            EditorApplication.update += OnUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnUpdate()
        {
            // Find the GameView type using reflection since it is internal
            var gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null) return;

            // Find all open GameView windows
            var gameViews = Resources.FindObjectsOfTypeAll(gameViewType) as EditorWindow[];
            if (gameViews != null)
            {
                foreach (var view in gameViews)
                {
                    // If the window has a UI root but doesn't have our container yet, inject it
                    if (view.rootVisualElement != null && view.rootVisualElement.Q(ContainerName) == null)
                    {
                        InjectUI(view.rootVisualElement);
                    }
                }
            }
        }

        private static void InjectUI(VisualElement root)
        {
            var container = new VisualElement();
            container.name = ContainerName;

            // Styling to make it look like a floating header tool
            container.style.position = Position.Absolute;
            container.style.top = 22; // Offset to sit below the window tab
            container.style.right = 5; 
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Center;
            container.style.backgroundColor = new StyleColor(new Color(0.15f, 0.15f, 0.15f, 0.9f));
            container.style.borderBottomLeftRadius = 5;
            container.style.borderBottomRightRadius = 5;
            container.style.borderTopLeftRadius = 5;
            container.style.borderTopRightRadius = 5;
            container.style.paddingLeft = 6;
            container.style.paddingRight = 6;
            container.style.paddingTop = 4;
            container.style.paddingBottom = 4;

            // Load saved settings
            bool isEnabled = EditorPrefs.GetBool(KeyEnabled, false);
            int rate = EditorPrefs.GetInt(KeyRate, DefaultRate);

            // Create Controls
            var toggle = new Toggle("Cap FPS");
            toggle.value = isEnabled;
            // Style text color to ensure visibility
            toggle.style.color = new StyleColor(Color.white); 
            
            var rateField = new IntegerField();
            rateField.value = rate;
            rateField.style.width = 40;
            rateField.style.marginLeft = 5;
            rateField.SetEnabled(isEnabled);
            rateField.isDelayed = true;

            // Events
            toggle.RegisterValueChangedCallback(evt => 
            {
                bool active = evt.newValue;
                EditorPrefs.SetBool(KeyEnabled, active);
                rateField.SetEnabled(active);
                ApplyFrameRate(active, rateField.value);
            });

            rateField.RegisterValueChangedCallback(evt =>
            {
                int newRate = evt.newValue;
                if (newRate < 1) newRate = 1;
                
                rateField.SetValueWithoutNotify(newRate);
                EditorPrefs.SetInt(KeyRate, newRate);
                
                if (toggle.value)
                {
                    ApplyFrameRate(true, newRate);
                }
            });

            container.Add(toggle);
            container.Add(rateField);
            root.Add(container);
            
            // Apply immediately if already in play mode when injected
            if (Application.isPlaying)
            {
                ApplyFrameRate(isEnabled, rate);
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                bool isEnabled = EditorPrefs.GetBool(KeyEnabled, false);
                int rate = EditorPrefs.GetInt(KeyRate, DefaultRate);
                ApplyFrameRate(isEnabled, rate);
            }
        }

        private static void ApplyFrameRate(bool enabled, int rate)
        {
            if (Application.isPlaying)
            {
                Application.targetFrameRate = enabled ? rate : -1;
                if (enabled)
                {
                    QualitySettings.vSyncCount = 0;
                }
            }
        }
    }
}
