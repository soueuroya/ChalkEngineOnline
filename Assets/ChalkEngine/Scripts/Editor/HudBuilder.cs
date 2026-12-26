using System.Linq;
using ChalkEngine.Core;
using ChalkEngine.Game;
using ChalkEngine.Online;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ChalkEngine.EditorTools
{
    /// <summary>Lays out the HUD and menus. The result is ordinary UGUI that can be edited in the scene.</summary>
    internal static class HudBuilder
    {
        private static readonly Vector2 TopLeft = new Vector2(0, 1), Top = new Vector2(0.5f, 1), TopRight = Vector2.one;
        private static readonly Vector2 Bottom = new Vector2(0.5f, 0), BottomLeft = Vector2.zero, Middle = new Vector2(0.5f, 0.5f);
        private static readonly Color Orange = new Color(1f, 0.62f, 0.36f), Red = new Color(1f, 0.45f, 0.4f);
        private static readonly Color Yellow = new Color(1f, 0.85f, 0.42f), Soft = new Color(1f, 1f, 1f, 0.6f);
        private static readonly Color Dim = new Color(0.04f, 0.055f, 0.05f, 0.965f);

        private static Font font;

        public static void Build(RunController run, CoopSession coop, Camera camera, Font uiFont, CharacterClassDefinition[] classes,
            params Object[][] counters)
        {
            font = uiFont;
            var canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasObject.transform;

            var hud = canvasObject.AddComponent<HudView>();
            var so = new SerializedObject(hud);
            Set(so, "run", run);

            // Everything about the train and the run sits in one quiet strip along the top.
            var strip = Rect("Top Strip", root, TopLeft, TopRight, Top);
            strip.anchoredPosition = Vector2.zero;
            strip.sizeDelta = new Vector2(0, 92);
            Shade(strip, 0.72f);
            Picture("Train", strip, ChalkArt.Get("Train"), Color.white, TopLeft, new Vector2(22, -10), new Vector2(118, 74));
            Fill(so, "trainBars", Icons(strip, "Slat", 4, TopLeft, new Vector2(140, -14), 62, 32));
            Label("Empty", strip, "E", 22, TextAnchor.MiddleCenter, TopLeft, new Vector2(312, -44), new Vector2(24, 28), Red);
            // Label and bar as on the right, so that both sides line up.
            Set(so, "fuelFill", Bar("Fuel Bar", strip, TopLeft, new Vector2(340, -44), new Vector2(200, 28), Orange));
            Label("Full", strip, "F", 22, TextAnchor.MiddleCenter, TopLeft, new Vector2(544, -44), new Vector2(24, 28));
            Set(so, "speedLabel", Label("Speed", strip, "", 20, TextAnchor.MiddleCenter, TopLeft, new Vector2(340, -12), new Vector2(200, 28), Soft));

            const float step = 92f, centre = 36f;
            var counterArray = ProjectBuilder.Property(so, "counters");
            counterArray.arraySize = counters.Length;
            for (int i = 0; i < counters.Length; i++)
            {
                var resource = (ResourceDefinition)counters[i][0];
                float x = (i - (counters.Length - 1) * 0.5f) * step + centre;
                var icon = Picture(resource.displayName, strip, resource.icon, Color.white, Top, new Vector2(x - 20, -20), new Vector2(50, 50));
                var element = counterArray.GetArrayElementAtIndex(i);
                ProjectBuilder.Fill(element.FindPropertyRelative("resources"), counters[i]);
                element.FindPropertyRelative("label").objectReferenceValue =
                    Label("Count", strip, "0", 24, TextAnchor.MiddleLeft, Top, new Vector2(x + 31, -26), new Vector2(46, 40));
                element.FindPropertyRelative("icon").objectReferenceValue = icon;
            }

            Set(so, "distanceLabel", Label("Distance", strip, "0 m", 32, TextAnchor.MiddleRight, TopRight, new Vector2(-348, -24), new Vector2(150, 44)));
            Set(so, "eraserLabel", Label("Eraser", strip, "", 20, TextAnchor.MiddleRight, TopRight, new Vector2(-24, -12), new Vector2(300, 28)));
            Set(so, "eraserFill", Bar("Pressure", strip, TopRight, new Vector2(-24, -44), new Vector2(300, 28), Red));

            // Messages
            Set(so, "banner", Label("Banner", root, "", 34, TextAnchor.MiddleCenter, Top, new Vector2(0, -108), new Vector2(1200, 46), Red));
            Set(so, "objective", Label("Objective", root, "", 26, TextAnchor.MiddleCenter, Top, new Vector2(0, -154), new Vector2(1300, 40), Yellow));
            Set(so, "toast", Label("Toast", root, "", 28, TextAnchor.MiddleCenter, Bottom, new Vector2(0, 206), new Vector2(1000, 40)));

            // Player, bottom centre: portrait, energy over hearts, inventory.
            const int slotCount = 6;
            const float slotSize = 100f, slotGap = 8f, slotsLeft = 384f;
            var player = Rect("Player", root, Vector2.zero, Vector2.one, Middle);
            player.offsetMin = player.offsetMax = Vector2.zero;
            Set(so, "playerPanel", player.gameObject);
            var bar = Rect("Status", player, Bottom, Bottom, Bottom);
            bar.sizeDelta = new Vector2(slotsLeft + slotCount * (slotSize + slotGap) + 12, 128);
            Shade(bar, 0.72f);
            Set(so, "portrait", Picture("Portrait", bar, null, Color.white, BottomLeft, new Vector2(20, 0), new Vector2(136, 148)));
            Fill(so, "energy", Icons(bar, "Energy", 5, TopLeft, new Vector2(166, -10), 52, 40, Yellow));
            Fill(so, "hearts", Icons(bar, "Heart", 5, TopLeft, new Vector2(166, -66), 52, 40, Red));

            var slots = ProjectBuilder.Property(so, "slots");
            slots.arraySize = slotCount;
            for (int i = 0; i < slotCount; i++)
            {
                var slot = Panel("Slot " + (i + 1), bar, TopLeft, new Vector2(slotsLeft + i * (slotSize + slotGap), -14), new Vector2(slotSize, slotSize));
                slot.gameObject.AddComponent<SlotButton>();
                Label("Key", slot, (i + 1).ToString(), 16, TextAnchor.UpperLeft, TopLeft, new Vector2(13, -10), new Vector2(24, 24), Soft);
                var element = slots.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("frame").objectReferenceValue = slot.GetComponent<Image>();
                element.FindPropertyRelative("icon").objectReferenceValue =
                    Picture("Icon", slot, null, Color.white, Middle, Vector2.zero, new Vector2(78, 78));
                element.FindPropertyRelative("amount").objectReferenceValue = Label("Amount", slot, "", 22, TextAnchor.LowerRight,
                    new Vector2(1, 0), new Vector2(-13, 9), new Vector2(50, 30));
            }
            Set(so, "itemHint", Label("Item Hint", player, "", 20, TextAnchor.MiddleCenter, Bottom, new Vector2(190, 134), new Vector2(660, 30), Soft));
            Label("Controls", player, "[A][D] move   [W] jump   [W][S] climb\n[E] use (hold)   [LMB] attack   [Esc] menu", 18, TextAnchor.LowerRight,
                new Vector2(1, 0), new Vector2(-24, 20), new Vector2(480, 60), Soft);

            // Prompt that floats over whatever can be used.
            var prompt = Rect("Prompt", player, BottomLeft, BottomLeft, Bottom);
            prompt.sizeDelta = new Vector2(400, 110);
            Set(so, "view", camera);
            Set(so, "prompt", prompt);
            Set(so, "promptTitle", Outlined(Label("Title", prompt, "", 24, TextAnchor.LowerCenter, Bottom, new Vector2(0, 76), new Vector2(400, 30), Soft)));
            Set(so, "promptKeys", Outlined(Label("Keys", prompt, "", 44, TextAnchor.LowerCenter, Bottom, new Vector2(0, 24), new Vector2(400, 52))));
            Set(so, "promptDetails", Outlined(Label("Details", prompt, "", 20, TextAnchor.LowerCenter, Bottom, Vector2.zero, new Vector2(400, 26), Yellow)));
            var holdFill = Bar("Hold", prompt, Bottom, new Vector2(0, -26), new Vector2(200, 24), Yellow);
            Set(so, "holdFill", holdFill);
            Set(so, "holdBar", holdFill.transform.parent.parent.gameObject);
            // The goods of a storage cart, above it.
            var shelf = Rect("Shelf", player, BottomLeft, BottomLeft, Bottom);
            shelf.sizeDelta = new Vector2(600, 120);
            Set(so, "shelf", shelf);
            Set(so, "shelfTitle", Outlined(Label("Title", shelf, "", 20, TextAnchor.LowerCenter, Bottom, new Vector2(0, 88), new Vector2(600, 26), Soft)));
            var goods = ProjectBuilder.Property(so, "shelfSlots");
            goods.arraySize = 6;
            for (int i = 0; i < goods.arraySize; i++)
            {
                var slot = Panel("Goods " + (i + 1), shelf, Bottom, Vector2.zero, new Vector2(84, 84));
                slot.gameObject.AddComponent<SlotButton>();
                Shade(Stretch("Back", slot, 6f), 0.75f);
                var element = goods.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("frame").objectReferenceValue = slot.GetComponent<Image>();
                element.FindPropertyRelative("icon").objectReferenceValue = Picture("Icon", slot, null, Color.white, Middle, Vector2.zero, new Vector2(62, 62));
                element.FindPropertyRelative("amount").objectReferenceValue = Outlined(Label("Amount", slot, "", 22, TextAnchor.LowerRight,
                    new Vector2(1, 0), new Vector2(-10, 7), new Vector2(50, 30)));
            }
            shelf.gameObject.SetActive(false);
            // Broken track ahead, at the right edge.
            var markers = ProjectBuilder.Property(so, "markers");
            markers.arraySize = 3;
            for (int i = 0; i < markers.arraySize; i++)
            {
                var marker = Rect("Broken Track Marker " + (i + 1), root, BottomLeft, BottomLeft, Middle);
                marker.sizeDelta = new Vector2(116, 116);
                Picture("Circle", marker, ChalkArt.Get("Marker"), Color.white, Middle, Vector2.zero, new Vector2(116, 116));
                var element = markers.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("root").objectReferenceValue = marker;
                element.FindPropertyRelative("pointer").objectReferenceValue =
                    Picture("Pointer", marker, ChalkArt.Get("Pointer"), Color.white, Middle, new Vector2(74, 0), new Vector2(46, 46)).rectTransform;
                element.FindPropertyRelative("distance").objectReferenceValue =
                    Outlined(Label("Distance", marker, "", 28, TextAnchor.MiddleCenter, Middle, new Vector2(0, -76), new Vector2(140, 36)));
                marker.gameObject.SetActive(false);
            }
            // What the crew has promised, out of the way on the right.
            Set(so, "jobs", Outlined(Label("Jobs", root, "", 21, TextAnchor.UpperRight, TopRight, new Vector2(-24, -198), new Vector2(600, 120), Soft)));
            so.ApplyModifiedPropertiesWithoutUndo();

            BuildCrewStrip(run, root);
            BuildMenus(run, coop, root, classes);
            BuildPauseMenu(run, root);
        }

        /// <summary>Small boxes with an icon and an amount, in the world below something that is for sale.</summary>
        public static void PriceTag(StationStand stand, Font uiFont, float y)
        {
            font = uiFont;
            const int most = 3;
            var canvas = new GameObject("Price", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            var root = (RectTransform)canvas.transform;
            root.SetParent(stand.transform, false);
            root.localPosition = new Vector3(0f, y, 0f);
            root.localScale = Vector3.one * 0.01f;
            root.sizeDelta = new Vector2(220, 60);
            var so = new SerializedObject(stand);
            Set(so, "priceTag", canvas);
            var prices = ProjectBuilder.Property(so, "prices");
            prices.arraySize = most;
            for (int i = 0; i < most; i++)
            {
                var frame = Panel("Price " + (i + 1), root, Middle, Vector2.zero, new Vector2(66, 54));
                frame.GetComponent<Image>().raycastTarget = false;
                Shade(Stretch("Back", frame, 4f), 0.92f);
                var element = prices.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("frame").objectReferenceValue = frame;
                element.FindPropertyRelative("icon").objectReferenceValue = Picture("Icon", frame, null, Color.white, Middle, new Vector2(-8, 5), new Vector2(40, 40));
                element.FindPropertyRelative("amount").objectReferenceValue = Outlined(Label("Amount", frame, "", 22, TextAnchor.LowerRight,
                    new Vector2(1, 0), new Vector2(-7, 4), new Vector2(46, 26)));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform Stretch(string name, Transform parent, float inset)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.one, Middle);
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
            return rect;
        }

        /// <summary>Who travels along. Only shows with hired hands.</summary>
        private static void BuildCrewStrip(RunController run, Transform root)
        {
            const int most = RunSession.MaxCrew;
            var strip = Rect("Crew Strip", root, TopLeft, TopLeft, TopLeft);
            strip.anchoredPosition = new Vector2(24, -104);
            strip.sizeDelta = new Vector2(most * 92, 120);
            var so = new SerializedObject(root.gameObject.AddComponent<CrewStrip>());
            Set(so, "run", run);
            Set(so, "strip", strip.gameObject);
            var cards = ProjectBuilder.Property(so, "cards");
            cards.arraySize = most;
            for (int i = 0; i < most; i++)
            {
                var card = Panel("Crew " + (i + 1), strip, TopLeft, new Vector2(i * 92, 0), new Vector2(84, 84));
                card.GetComponent<Image>().raycastTarget = false;
                var element = cards.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("frame").objectReferenceValue = card.GetComponent<Image>();
                element.FindPropertyRelative("portrait").objectReferenceValue =
                    Picture("Portrait", card, null, Color.white, Middle, new Vector2(0, 2), new Vector2(66, 66));
                element.FindPropertyRelative("label").objectReferenceValue =
                    Outlined(Label("Health", card, "", 18, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-9, 5), new Vector2(60, 24)));
            }
            Label("Switch", strip, "[Tab] switch", 18, TextAnchor.UpperLeft, TopLeft, new Vector2(4, -90), new Vector2(200, 26), Soft);
            so.ApplyModifiedPropertiesWithoutUndo();
            strip.gameObject.SetActive(false);
        }

        private static void BuildPauseMenu(RunController run, Transform root)
        {
            var so = new SerializedObject(root.gameObject.AddComponent<PauseMenu>());
            var panel = Overlay("Pause", root);
            Set(so, "run", run);
            Set(so, "panel", panel.gameObject);
            Set(so, "title", Label("Title", panel, "PAUSED", 72, TextAnchor.MiddleCenter, Middle, new Vector2(0, 375), new Vector2(900, 100)));
            var volumes = ProjectBuilder.Property(so, "volumes");
            var channels = (AudioChannel[])System.Enum.GetValues(typeof(AudioChannel));
            volumes.arraySize = channels.Length;
            for (int i = 0; i < channels.Length; i++) Volume(volumes.GetArrayElementAtIndex(i), channels[i], panel, 275 - i * 78);
            Toggle(so, "shake", panel, new Vector2(-242, -130));
            Toggle(so, "repair", panel, new Vector2(242, -130));
            Set(so, "resume", TextButton("Resume", panel, "Back to the train", Middle, new Vector2(0, -222), new Vector2(340, 80)));
            Set(so, "restart", TextButton("New Run", panel, "New run", Middle, new Vector2(-130, -310), new Vector2(240, 70)));
            Set(so, "quit", TextButton("Quit", panel, "Quit game", Middle, new Vector2(130, -310), new Vector2(240, 70)));
            Label("Keys", panel, "[A][D] move   [W] jump, climb up   [S] step down, climb down   [E] use   [Q] other   [F] eat   [G] drop   hold a key to go on\n"
                + "[LMB] attack   [1-6], wheel or click: slot   click goods above a cart: take   [Tab] switch crew member   [Esc] close", 22, TextAnchor.MiddleCenter, Middle,
                new Vector2(0, -400), new Vector2(1500, 70), Soft);
            so.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
        }

        private static void Volume(SerializedProperty row, AudioChannel channel, Transform panel, float y)
        {
            string text = channel.ToString();
            row.FindPropertyRelative("channel").enumValueIndex = (int)channel;
            Label(text, panel, text, 30, TextAnchor.MiddleRight, Middle, new Vector2(-330, y), new Vector2(260, 50));
            row.FindPropertyRelative("down").objectReferenceValue =
                TextButton(text + " Down", panel, "-", Middle, new Vector2(-150, y), new Vector2(66, 62));
            row.FindPropertyRelative("fill").objectReferenceValue =
                Bar(text + " Bar", panel, Middle, new Vector2(40, y), new Vector2(280, 36), Yellow);
            row.FindPropertyRelative("up").objectReferenceValue =
                TextButton(text + " Up", panel, "+", Middle, new Vector2(230, y), new Vector2(66, 62));
            row.FindPropertyRelative("percent").objectReferenceValue =
                Label(text + " Percent", panel, "", 26, TextAnchor.MiddleLeft, Middle, new Vector2(335, y), new Vector2(110, 50), Soft);
        }

        private static void Toggle(SerializedObject so, string field, Transform panel, Vector2 position)
        {
            var button = TextButton(field, panel, "", Middle, position, new Vector2(460, 70));
            Set(so, field, button);
            Set(so, field + "Label", button.GetComponentInChildren<Text>());
        }

        private static void BuildMenus(RunController run, CoopSession coop, Transform root, CharacterClassDefinition[] classes)
        {
            var menus = root.gameObject.AddComponent<RunMenus>();
            var so = new SerializedObject(menus);
            Set(so, "run", run);

            var select = Overlay("Class Select", root);
            Set(so, "selectPanel", select.gameObject);
            Label("Title", select, "CHALK ENGINE", 84, TextAnchor.MiddleCenter, Middle, new Vector2(0, 350), new Vector2(1200, 110));
            Label("Subtitle", select, "Choose your crew member", 32, TextAnchor.MiddleCenter, Middle, new Vector2(0, 268), new Vector2(1000, 50));
            var buttons = new Object[classes.Length];
            var figures = new Object[classes.Length];
            for (int i = 0; i < classes.Length; i++)
            {
                var card = Panel(classes[i].displayName, select, Middle, new Vector2((i - (classes.Length - 1) * 0.5f) * 410f, -20), new Vector2(380, 440));
                buttons[i] = card.gameObject.AddComponent<Button>();
                figures[i] = Picture("Figure", card, classes[i].animations.Find(CharacterMotion.Idle).frames[0], Color.white,
                    Top, new Vector2(0, -8), new Vector2(250, 232));
                Label("Name", card, classes[i].displayName, 34, TextAnchor.MiddleCenter, Top, new Vector2(0, -248), new Vector2(350, 46), classes[i].accent);
                Label("Text", card, classes[i].description, 21, TextAnchor.UpperCenter, Top, new Vector2(0, -304), new Vector2(350, 100));
                Label("Key", card, $"[{i + 1}]", 26, TextAnchor.MiddleCenter, Bottom, new Vector2(0, 18), new Vector2(100, 40), new Color(1, 1, 1, 0.6f));
            }
            Fill(so, "classButtons", buttons);
            Fill(so, "classFigures", figures);
            Label("Hint", select, "Non-specialist work costs energy. Food brings it back.", 22, TextAnchor.MiddleCenter, Middle,
                new Vector2(0, 226), new Vector2(1200, 34), new Color(1, 1, 1, 0.7f));
            var modes = new Object[run.Modes.Length];
            Label("Mode Title", select, "GAME MODE  [M]", 24, TextAnchor.MiddleRight, Middle, new Vector2(-440, -290), new Vector2(260, 40), Yellow);
            for (int i = 0; i < modes.Length; i++)
                modes[i] = TextButton("Mode " + run.Modes[i].displayName, select, run.Modes[i].displayName, Middle, new Vector2(-175 + i * 250, -290), new Vector2(236, 66));
            Fill(so, "modeButtons", modes);
            Set(so, "modeText", Label("Mode Text", select, "", 23, TextAnchor.MiddleCenter, Middle, new Vector2(0, -348), new Vector2(1300, 34)));
            ProjectBuilder.Property(so, "chosenMode").colorValue = Yellow;

            var end = Overlay("Run Over", root);
            Set(so, "endPanel", end.gameObject);
            Set(so, "endTitle", Label("Title", end, "", 72, TextAnchor.MiddleCenter, Middle, new Vector2(0, 230), new Vector2(1600, 100), Red));
            Label("Why", end, "WHAT HAPPENED", 22, TextAnchor.MiddleCenter, Middle, new Vector2(0, 142), new Vector2(600, 30), new Color(1, 1, 1, 0.55f));
            Set(so, "endReason", Wrapped(Label("Reason", end, "", 34, TextAnchor.UpperCenter, Middle, new Vector2(0, 80), new Vector2(1100, 86))));
            Label("How", end, "NEXT TIME", 22, TextAnchor.MiddleCenter, Middle, new Vector2(0, 12), new Vector2(600, 30), new Color(1, 1, 1, 0.55f));
            Set(so, "endAdvice", Wrapped(Label("Advice", end, "", 32, TextAnchor.UpperCenter, Middle, new Vector2(0, -68), new Vector2(1100, 120),
                new Color(1f, 0.85f, 0.42f))));
            Set(so, "endDetails", Label("Details", end, "", 24, TextAnchor.MiddleCenter, Middle, new Vector2(0, -300), new Vector2(1200, 40),
                new Color(1, 1, 1, 0.7f)));
            var restart = Panel("Restart", end, Middle, new Vector2(0, -215), new Vector2(320, 90));
            Label("Text", restart, "New run", 34, TextAnchor.MiddleCenter, Middle, Vector2.zero, new Vector2(300, 60));
            Set(so, "restartButton", restart.gameObject.AddComponent<Button>());
            so.ApplyModifiedPropertiesWithoutUndo();
            BuildCoopMenu(run, coop, root, select, end);
            end.gameObject.SetActive(false);
        }

        private static void BuildCoopMenu(RunController run, CoopSession coop, Transform root, Transform select, Transform end)
        {
            var so = new SerializedObject(root.gameObject.AddComponent<CoopMenu>());
            Set(so, "run", run);
            Set(so, "coop", coop);
            var row = Rect("Play Together", select, Middle, Middle, Middle);
            row.anchoredPosition = new Vector2(0, -412);
            row.sizeDelta = new Vector2(1200, 76);
            Set(so, "aloneRow", row.gameObject);
            Label("Title", row, "PLAY TOGETHER", 24, TextAnchor.MiddleRight, Middle, new Vector2(-440, 0), new Vector2(260, 40), Yellow);
            Set(so, "hostButton", TextButton("Host", row, "Host a run", Middle, new Vector2(-170, 0), new Vector2(240, 70)));
            Label("Or", row, "or", 22, TextAnchor.MiddleCenter, Middle, new Vector2(-22, 0), new Vector2(50, 40), Soft);
            var field = Panel("Address", row, Middle, new Vector2(170, 0), new Vector2(310, 70));
            var input = field.gameObject.AddComponent<InputField>();
            input.textComponent = Label("Text", field, "", 24, TextAnchor.MiddleCenter, Middle, Vector2.zero, new Vector2(270, 44));
            input.placeholder = Label("Hint", field, "code from the host", 22, TextAnchor.MiddleCenter, Middle, Vector2.zero, new Vector2(270, 44), Soft);
            input.textComponent.supportRichText = false;
            input.characterLimit = 64;
            Set(so, "address", input);
            Set(so, "joinButton", TextButton("Join", row, "Join", Middle, new Vector2(420, 0), new Vector2(150, 70)));
            Set(so, "copyButton", TextButton("Copy", select, "Copy code", Middle, new Vector2(250, -412), new Vector2(220, 70)));
            Set(so, "leaveButton", TextButton("Leave", select, "Leave", Middle, new Vector2(0, -412), new Vector2(200, 70)));
            Set(so, "status", Label("Co-op Status", select, "", 24, TextAnchor.MiddleCenter, Middle, new Vector2(0, -482), new Vector2(1500, 40), Yellow));
            Set(so, "leaveAtEndButton", TextButton("Leave", end, "Leave crew", Middle, new Vector2(0, -385), new Vector2(260, 70)));
            Set(so, "crewNote", Label("Crew", root, "", 20, TextAnchor.UpperLeft, TopLeft, new Vector2(24, -104), new Vector2(700, 30), Soft));
            select.SetAsLastSibling();
            end.SetAsLastSibling();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button TextButton(string name, Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var frame = Panel(name, parent, anchor, position, size);
            Label("Text", frame, text, 26, TextAnchor.MiddleCenter, Middle, Vector2.zero, size);
            return frame.gameObject.AddComponent<Button>();
        }

        private static void Set(SerializedObject so, string field, Object value) =>
            ProjectBuilder.Property(so, field).objectReferenceValue = value;

        private static void Fill(SerializedObject so, string field, Object[] values) =>
            ProjectBuilder.Fill(ProjectBuilder.Property(so, field), values);

        private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            return rect;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Rect(name, parent, anchor, anchor, anchor);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Picture(name, parent, ChalkArt.Get("Frame"), Color.white, anchor, position, size);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.raycastTarget = true;
            return image.rectTransform;
        }

        private static RectTransform Overlay(string name, Transform parent)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.one, Middle);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.gameObject.AddComponent<Image>().color = Dim;
            return rect;
        }

        private static Image Bar(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var frame = Panel(name, parent, anchor, position, size);
            var area = Rect("Area", frame, Vector2.zero, Vector2.one, Middle);
            area.offsetMin = new Vector2(8, 7);
            area.offsetMax = new Vector2(-8, -7);
            var fill = Rect("Fill", area, Vector2.zero, Vector2.one, Middle);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var image = fill.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Object[] Icons(Transform parent, string sprite, int count, Vector2 anchor, Vector2 position, float size, float step,
            Color? color = null) =>
            Enumerable.Range(0, count).Select(i => (Object)Picture(sprite + " " + (i + 1), parent, ChalkArt.Get(sprite), color ?? Color.white,
                anchor, position + new Vector2(i * step, 0f), new Vector2(size, size))).ToArray();

        private static void Shade(RectTransform rect, float opacity)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(Dim.r, Dim.g, Dim.b, opacity);
            image.raycastTarget = false;
        }

        private static Text Wrapped(Text label)
        {
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }

        /// <summary>A board-coloured rim, so that text stays readable over the drawings.</summary>
        private static Text Outlined(Text label)
        {
            var rim = label.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.07f, 0.09f, 0.085f, 0.9f);
            rim.effectDistance = new Vector2(3f, -3f);
            return label;
        }

        private static Text Label(string name, Transform parent, string text, int size, TextAnchor alignment, Vector2 anchor,
            Vector2 position, Vector2 dimensions, Color? color = null)
        {
            var rect = Rect(name, parent, anchor, anchor, anchor);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color ?? Color.white;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
    }
}
