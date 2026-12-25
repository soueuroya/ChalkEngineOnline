using System;
using System.Linq;
using System.Reflection;
using ChalkEngine.Game;
using UnityEditor;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace ChalkEngine.EditorTools
{
    /// <summary>
    /// Creates the audio mixer: a master group, one below it for every other channel, and an exposed volume for each.
    /// Unity only offers this through its mixer window, so it goes through the classes behind that window.
    /// A mixer that exists is never touched, so effects and levels can be set by hand.
    /// </summary>
    internal static class MixerBuilder
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static AudioMixer LoadOrCreate(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if (existing != null) return existing;
            var type = Editor("AudioMixerController");
            var mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { path });
            object master = type.GetProperty("masterGroup", Any).GetValue(mixer);
            foreach (var channel in Channels)
            {
                object group = master;
                if (channel != AudioChannel.Master)
                {
                    group = Call(mixer, "CreateNewGroup", channel.ToString(), false);
                    Call(mixer, "AddChildToParent", group, master);
                }
                object guid = Call(group, "GetGUIDForVolume");
                Call(mixer, "AddExposedParameter", Activator.CreateInstance(Editor("AudioGroupParameterPath"), group, guid));
                Name(mixer, guid, channel + "Volume");
            }
            ShowAll(mixer);
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
            return mixer;
        }

        /// <summary>The mixer window lists groups by view, and expects at least one.</summary>
        private static void ShowAll(AudioMixer mixer)
        {
            var groups = mixer.FindMatchingGroups("");
            var guids = Array.CreateInstance(typeof(GUID), groups.Length);
            for (int i = 0; i < groups.Length; i++) guids.SetValue(groups[i].GetType().GetProperty("groupID", Any).GetValue(groups[i]), i);
            object view = Activator.CreateInstance(Editor("MixerGroupView"));
            view.GetType().GetField("guids", Any).SetValue(view, guids);
            view.GetType().GetField("name", Any).SetValue(view, "View");
            var views = Array.CreateInstance(view.GetType(), 1);
            views.SetValue(view, 0);
            mixer.GetType().GetProperty("views", Any).SetValue(mixer, views);
        }

        /// <summary>In the order of the channels.</summary>
        public static Object[] Groups(AudioMixer mixer) => Channels
            .Select(channel => (Object)mixer.FindMatchingGroups("").First(group => group.name == channel.ToString())).ToArray();

        private static AudioChannel[] Channels => (AudioChannel[])Enum.GetValues(typeof(AudioChannel));

        private static void Name(AudioMixer mixer, object guid, string name)
        {
            var property = mixer.GetType().GetProperty("exposedParameters", Any);
            var exposed = (Array)property.GetValue(mixer);
            for (int i = 0; i < exposed.Length; i++)
            {
                object parameter = exposed.GetValue(i);
                var type = parameter.GetType();
                if (!type.GetField("guid", Any).GetValue(parameter).Equals(guid)) continue;
                type.GetField("name", Any).SetValue(parameter, name);
                exposed.SetValue(parameter, i);
            }
            property.SetValue(mixer, exposed);
        }

        private static Type Editor(string name) => typeof(AssetDatabase).Assembly.GetType("UnityEditor.Audio." + name, true);

        private static object Call(object target, string method, params object[] arguments) =>
            target.GetType().GetMethods(Any).First(m => m.Name == method && m.GetParameters().Length == arguments.Length).Invoke(target, arguments);
    }
}
