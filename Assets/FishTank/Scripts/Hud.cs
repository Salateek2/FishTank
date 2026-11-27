using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FishTank
{
    /// <summary>Title screen and in-game HUD, built in code so the scene needs no UI setup.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly Color ButtonColor = new Color(1f, 0.6f, 0.1f, 1f);
        static readonly Color ButtonHoverColor = new Color(1f, 0.78f, 0.3f, 1f);
        static readonly Color DashReadyColor = new Color(0.3f, 0.9f, 1f, 1f);
        static readonly Color DashChargingColor = new Color(0.45f, 0.6f, 0.7f, 0.8f);

        Text scoreText;
        Text livesText;
        Text messageText;
        Text treasureText;
        Text bannerText;
        Coroutine bannerRoutine;
        RectTransform growthFill;

        GameObject hudGroup;
        GameObject titleGroup;
        RectTransform titleText;
        RectTransform newGameButton;
        Image newGameImage;
        float buttonScale = 1f;
        static readonly Color HowToColor = new Color(0.1f, 0.55f, 0.75f, 1f);
        static readonly Color HowToHoverColor = new Color(0.25f, 0.72f, 0.92f, 1f);
        /// <summary>Phone or tablet (the Android app, or the web build in a mobile browser): show touch help only.</summary>
        static bool Mobile => Application.isMobilePlatform;

        RectTransform howToButton;
        Image howToImage;
        GameObject howToGroup;
        float howToScale = 1f;

        Font font;
        GameObject comboGroup;
        Text comboText;
        RectTransform comboFill;
        int shownCombo = 1;
        float comboPunch;
        RectTransform dashFill;
        Image dashImage;
        static readonly Color FrenzyColor = new Color(1f, 0.45f, 0.1f, 1f);
        RectTransform frenzyFill;
        Image frenzyImage;
        Image frenzyTint;
        Text frenzyLabel;
        RectTransform growthBar;
        Text levelText;
        Text missionText;
        Text powerUpText;
        Text bestText;
        RectTransform menuButton;
        GameObject panelGroup;
        Text panelStats;
        Text panelCompleted;
        readonly Text[] panelTitles = new Text[Missions.Slots];
        readonly Text[] panelRewards = new Text[Missions.Slots];
        readonly RectTransform[] panelFills = new RectTransform[Missions.Slots];
        RectTransform markerRoot;
        readonly List<Image> markers = new List<Image>();

        public static Hud Create()
        {
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var hud = go.AddComponent<Hud>();
            hud.Build(go.transform);
            return hud;
        }

        void Build(Transform root)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // ---- In-game HUD ----
            var hudRoot = MakeStretch(root, "InGame");
            hudGroup = hudRoot.gameObject;
            markerRoot = MakeStretch(hudRoot, "Markers");

            scoreText = MakeText(hudRoot, font, "Score", new Vector2(0f, 1f), new Vector2(40f, -30f),
                new Vector2(500f, 70f), 48, TextAnchor.UpperLeft);
            livesText = MakeText(hudRoot, font, "Lives", new Vector2(1f, 1f), new Vector2(-40f, -30f),
                new Vector2(500f, 70f), 48, TextAnchor.UpperRight);

            treasureText = MakeText(hudRoot, font, "Treasure", new Vector2(0f, 1f), new Vector2(40f, -92f),
                new Vector2(600f, 50f), 34, TextAnchor.UpperLeft);
            treasureText.color = new Color(1f, 0.88f, 0.4f, 1f);

            // Zone discoveries and big finds are announced under the combo counter.
            bannerText = MakeText(hudRoot, font, "Banner", new Vector2(0.5f, 1f), new Vector2(0f, -300f),
                new Vector2(1500f, 220f), 84, TextAnchor.MiddleCenter);
            bannerText.gameObject.SetActive(false);

            // Growth bar: how close the player is to ruling the tank.
            var bar = MakeRect(hudRoot, "Growth", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(520f, 28f));
            bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            growthBar = bar;

            // Current level, above the growth bar.
            levelText = MakeText(hudRoot, font, "Level", new Vector2(0.5f, 1f), new Vector2(0f, -4f),
                new Vector2(520f, 34f), 26, TextAnchor.MiddleCenter);

            // The three missions in hand, down the left side.
            missionText = MakeText(hudRoot, font, "Missions", new Vector2(0f, 1f), new Vector2(40f, -150f),
                new Vector2(760f, 200f), 28, TextAnchor.UpperLeft);

            // Opens the missions panel; the same as pressing Tab, for touch screens and mice.
            menuButton = MakeRect(hudRoot, "MenuButton", new Vector2(1f, 1f), new Vector2(-40f, -100f),
                new Vector2(260f, 54f));
            var menuImage = menuButton.gameObject.AddComponent<Image>();
            menuImage.color = new Color(0f, 0f, 0f, 0.45f);
            menuImage.raycastTarget = false;
            var menuLabel = MakeText(menuButton, font, "Label", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(260f, 54f), 26, TextAnchor.MiddleCenter);
            menuLabel.text = Mobile ? "MISSIONS" : "MISSIONS  [Tab]";

            // Power-ups that are running, above the frenzy bar.
            powerUpText = MakeText(hudRoot, font, "PowerUps", new Vector2(0.5f, 0f), new Vector2(0f, 162f),
                new Vector2(1000f, 40f), 30, TextAnchor.MiddleCenter);
            powerUpText.color = new Color(0.4f, 0.95f, 1f, 1f);
            powerUpText.text = string.Empty;

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            growthFill = fillGo.GetComponent<RectTransform>();
            growthFill.SetParent(bar, false);
            growthFill.anchorMin = Vector2.zero;
            growthFill.anchorMax = new Vector2(0f, 1f);
            growthFill.offsetMin = Vector2.zero;
            growthFill.offsetMax = Vector2.zero;
            fillGo.AddComponent<Image>().color = ButtonColor;

            // Combo multiplier with a draining timer, just under the growth bar.
            var comboRoot = MakeStretch(hudRoot, "Combo");
            comboGroup = comboRoot.gameObject;
            comboText = MakeText(comboRoot, font, "ComboText", new Vector2(0.5f, 1f), new Vector2(0f, -85f),
                new Vector2(600f, 80f), 64, TextAnchor.MiddleCenter);
            comboText.color = new Color(1f, 0.85f, 0.2f, 1f);
            comboFill = MakeBar(comboRoot, "ComboTimer", new Vector2(0.5f, 1f), new Vector2(0f, -172f),
                new Vector2(240f, 10f), new Color(1f, 0.85f, 0.2f, 1f), out _);
            comboGroup.SetActive(false);

            // Dash cooldown, bottom centre.
            var dashLabel = MakeText(hudRoot, font, "DashLabel", new Vector2(0.5f, 0f), new Vector2(0f, 56f),
                new Vector2(300f, 40f), 28, TextAnchor.MiddleCenter);
            dashLabel.text = "BOOST";
            dashFill = MakeBar(hudRoot, "Dash", new Vector2(0.5f, 0f), new Vector2(0f, 36f),
                new Vector2(220f, 14f), DashReadyColor, out dashImage);

            // Frenzy bar, just above the boost bar: fills as you eat, then drains while the frenzy lasts.
            frenzyLabel = MakeText(hudRoot, font, "FrenzyLabel", new Vector2(0.5f, 0f), new Vector2(0f, 122f),
                new Vector2(500f, 40f), 28, TextAnchor.MiddleCenter);
            frenzyLabel.text = "FRENZY";
            frenzyFill = MakeBar(hudRoot, "Frenzy", new Vector2(0.5f, 0f), new Vector2(0f, 100f),
                new Vector2(320f, 16f), FrenzyColor, out frenzyImage);

            // Warm wash over the whole screen while a frenzy is on. First child, so it sits behind the rest.
            var tint = MakeStretch(hudRoot, "FrenzyTint");
            tint.SetAsFirstSibling();
            frenzyTint = tint.gameObject.AddComponent<Image>();
            frenzyTint.color = Color.clear;
            frenzyTint.raycastTarget = false;

            // ---- Title screen (the live tank keeps swimming behind it) ----
            var titleRoot = MakeStretch(root, "Title");
            titleGroup = titleRoot.gameObject;
            var dim = titleGroup.AddComponent<Image>();
            dim.color = new Color(0f, 0.08f, 0.18f, 0.3f);
            dim.raycastTarget = false;

            var title = MakeText(titleRoot, font, "TitleText", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f),
                new Vector2(1700f, 240f), 170, TextAnchor.MiddleCenter);
            title.text = "FISH TANK";
            titleText = title.rectTransform;

            var tagline = MakeText(titleRoot, font, "Tagline", new Vector2(0.5f, 0.5f), new Vector2(0f, 165f),
                new Vector2(1600f, 70f), 44, TextAnchor.MiddleCenter);
            tagline.text = "Eat the small ones. Run from the big ones.";

            newGameButton = MakeRect(titleRoot, "NewGame", new Vector2(0.5f, 0.5f), new Vector2(0f, -250f),
                new Vector2(520f, 130f));
            newGameImage = newGameButton.gameObject.AddComponent<Image>();
            newGameImage.color = ButtonColor;
            newGameImage.raycastTarget = false;
            var label = MakeText(newGameButton, font, "Label", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(520f, 130f), 64, TextAnchor.MiddleCenter);
            label.text = "NEW GAME";

            // Smaller button under NEW GAME that opens the how-to-play screen.
            howToButton = MakeRect(titleRoot, "HowToPlay", new Vector2(0.5f, 0.5f), new Vector2(0f, -395f),
                new Vector2(420f, 90f));
            howToImage = howToButton.gameObject.AddComponent<Image>();
            howToImage.color = HowToColor;
            howToImage.raycastTarget = false;
            var howToLabel = MakeText(howToButton, font, "Label", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(420f, 90f), 40, TextAnchor.MiddleCenter);
            howToLabel.text = Mobile ? "HOW TO PLAY" : "HOW TO PLAY  [H]";

            bestText = MakeText(titleRoot, font, "Best", new Vector2(0.5f, 0.5f), new Vector2(0f, -130f),
                new Vector2(900f, 60f), 40, TextAnchor.MiddleCenter);
            bestText.color = new Color(1f, 0.88f, 0.4f, 1f);
            bestText.text = string.Empty;

            titleGroup.SetActive(false);

            BuildHowTo(root);
            BuildPanel(root);

            // ---- Centre message (game over, win, errors), drawn on top ----
            messageText = MakeText(root, font, "Message", new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(1600f, 700f), 56, TextAnchor.MiddleCenter);
        }

        // ---- How to play (from the title screen): every control and the basic rules.
        void BuildHowTo(Transform root)
        {
            var panel = MakeStretch(root, "HowTo");
            howToGroup = panel.gameObject;
            var dim = howToGroup.AddComponent<Image>();
            dim.color = new Color(0f, 0.06f, 0.14f, 0.92f);
            dim.raycastTarget = false;

            var centre = new Vector2(0.5f, 0.5f);

            var heading = MakeText(panel, font, "Heading", centre, new Vector2(0f, 450f),
                new Vector2(1200f, 90f), 72, TextAnchor.MiddleCenter);
            heading.text = "HOW TO PLAY";

            var goal = MakeText(panel, font, "Goal", centre, new Vector2(0f, 375f),
                new Vector2(1600f, 50f), 34, TextAnchor.MiddleCenter);
            goal.text = "Eat smaller fish to grow. Fill the growth bar to rule the tank. Don't get eaten!";
            goal.color = new Color(1f, 0.88f, 0.4f, 1f);

            // Two columns: controls on the left, what you see in the water on the right.
            var controlsHead = MakeText(panel, font, "ControlsHead", centre, new Vector2(-430f, 300f),
                new Vector2(780f, 50f), 42, TextAnchor.MiddleLeft);
            controlsHead.text = "<color=#FF9919>CONTROLS</color>";

            var controls = MakeText(panel, font, "Controls", centre, new Vector2(-430f, 60f),
                new Vector2(780f, 420f), 30, TextAnchor.UpperLeft);
            controls.lineSpacing = 1.2f;
            controls.text = Mobile
                ? "<color=#66F2FF>SWIM</color>\n" +
                  "  Put a finger down anywhere and drag\n" +
                  "  the way you want to swim\n" +
                  "  (the further you drag, the faster)\n" +
                  "<color=#66F2FF>BOOST</color>  (uses the boost bar)\n" +
                  "  While swimming, hold a second finger\n" +
                  "  down anywhere\n" +
                  "<color=#66F2FF>MISSIONS + PAUSE</color>\n" +
                  "  Tap the MISSIONS button\n" +
                  "  Tap anywhere to carry on"
                : "<color=#66F2FF>SWIM</color>\n" +
                  "  Mouse: your fish chases the cursor\n" +
                  "  Keys: W A S D  or  arrow keys\n" +
                  "  Gamepad: left stick\n" +
                  "<color=#66F2FF>BOOST</color>  (uses the boost bar)\n" +
                  "  Hold left click, Space or Shift\n" +
                  "  Gamepad: A / right trigger\n" +
                  "<color=#66F2FF>MISSIONS + PAUSE</color>\n" +
                  "  Tab, the MISSIONS button, or gamepad Select\n" +
                  "  Esc or click to carry on";

            var guideHead = MakeText(panel, font, "GuideHead", centre, new Vector2(430f, 300f),
                new Vector2(780f, 50f), 42, TextAnchor.MiddleLeft);
            guideHead.text = "<color=#FF9919>IN THE WATER</color>";

            var guide = MakeText(panel, font, "Guide", centre, new Vector2(430f, 60f),
                new Vector2(780f, 420f), 30, TextAnchor.UpperLeft);
            guide.lineSpacing = 1.2f;
            guide.text =
                "<color=#66FF80>GREEN</color> marker: food, eat it\n" +
                "<color=#FF4033>RED</color> marker: danger, swim away\n" +
                "  Flashing red: it's lunging, dodge sideways or boost\n" +
                "<color=#CC66FF>PURPLE</color>: lionfish are poison\n" +
                "<color=#FFE64D>YELLOW</color>: puffers are spiky until they tire\n" +
                "A glowing pearl in the dark may be an ANGLERFISH\n" +
                "Eat quickly to chain COMBOS and fill the FRENZY bar,\n" +
                "  then eat everything while it lasts\n" +
                "Open chests for <color=#66F2FF>SHIELD</color>, <color=#66F2FF>MAGNET</color> or <color=#66F2FF>RUSH</color>";

            var footer = MakeText(panel, font, "Footer", new Vector2(0.5f, 0f), new Vector2(0f, 50f),
                new Vector2(1200f, 50f), 30, TextAnchor.MiddleCenter);
            footer.text = Mobile ? "Tap anywhere to go back" : "Esc, H, Enter or click to go back";
            footer.color = new Color(1f, 1f, 1f, 0.7f);

            howToGroup.SetActive(false);
        }

        // ---- Missions panel (Tab): missions, progress and a guide to the fish. The game is paused behind it.
        void BuildPanel(Transform root)
        {
            var panel = MakeStretch(root, "Panel");
            panelGroup = panel.gameObject;
            var dim = panelGroup.AddComponent<Image>();
            dim.color = new Color(0f, 0.06f, 0.14f, 0.85f);
            dim.raycastTarget = false;

            var centre = new Vector2(0.5f, 0.5f);
            var gold = new Color(1f, 0.88f, 0.4f, 1f);

            var heading = MakeText(panel, font, "Heading", centre, new Vector2(0f, 440f),
                new Vector2(1200f, 90f), 72, TextAnchor.MiddleCenter);
            heading.text = "MISSIONS";

            panelStats = MakeText(panel, font, "Stats", centre, new Vector2(0f, 365f),
                new Vector2(1500f, 50f), 34, TextAnchor.MiddleCenter);
            panelStats.color = new Color(1f, 1f, 1f, 0.85f);

            for (int i = 0; i < Missions.Slots; i++)
            {
                float y = 260f - i * 115f;
                panelTitles[i] = MakeText(panel, font, "Mission" + i, centre, new Vector2(0f, y),
                    new Vector2(1000f, 50f), 40, TextAnchor.MiddleLeft);
                panelRewards[i] = MakeText(panel, font, "Reward" + i, centre, new Vector2(0f, y),
                    new Vector2(1000f, 50f), 32, TextAnchor.MiddleRight);
                panelRewards[i].color = gold;
                panelFills[i] = MakeBar(panel, "Progress" + i, centre, new Vector2(0f, y - 40f),
                    new Vector2(1000f, 18f), ButtonColor, out _);
            }

            panelCompleted = MakeText(panel, font, "Completed", centre, new Vector2(0f, -120f),
                new Vector2(1500f, 50f), 32, TextAnchor.MiddleCenter);
            panelCompleted.color = gold;

            var guide = MakeText(panel, font, "Guide", centre, new Vector2(0f, -295f),
                new Vector2(1500f, 280f), 28, TextAnchor.MiddleCenter);
            guide.lineSpacing = 1.15f;
            guide.text =
                "<color=#66FF80>GREEN</color> food     <color=#FF4033>RED</color> danger: when it flashes, dodge sideways or boost\n" +
                "<color=#CC66FF>LIONFISH</color> are poison     <color=#FFE64D>PUFFERS</color> are spiky until they tire     " +
                "TETRAS swim in schools: easy combos\n" +
                "PIRANHAS hunt in packs     SWORDFISH charge from far away     " +
                "that glowing pearl in the dark may be an ANGLERFISH\n" +
                "Chain combos to fill the FRENZY bar, then eat everything\n" +
                "Chests and missions give <color=#66F2FF>SHIELD</color> (one free escape), " +
                "<color=#66F2FF>MAGNET</color> (food comes to you) or <color=#66F2FF>RUSH</color> (unlimited boost)";

            var footer = MakeText(panel, font, "Footer", new Vector2(0.5f, 0f), new Vector2(0f, 40f),
                new Vector2(1200f, 50f), 30, TextAnchor.MiddleCenter);
            footer.text = "PAUSED     Tab, Esc or tap to carry on";
            footer.color = new Color(1f, 1f, 1f, 0.7f);

            panelGroup.SetActive(false);
        }

        /// <summary>Opens or closes the missions panel, filling it in on the way.</summary>
        public void ShowPanel(bool show, Missions missions, string stats)
        {
            panelGroup.SetActive(show);
            if (!show || missions == null) return;

            panelStats.text = stats;
            panelCompleted.text = "Missions completed: " + missions.Completed;
            for (int i = 0; i < Missions.Slots; i++)
            {
                Mission m = missions.Active[i];
                panelTitles[i].text = m.title + "   <size=30><color=#FFE066>" + m.progress + " / " + m.goal + "</color></size>";
                panelRewards[i].text = "+" + m.points + "  " + m.reward.ToString().ToUpperInvariant();
                panelFills[i].anchorMax = new Vector2(m.Progress01, 1f);
            }
        }

        /// <summary>True on the frame the player asks to open or close the missions panel.</summary>
        public bool MenuPressed()
        {
            bool open = panelGroup.activeSelf;

            var k = Keyboard.current;
            if (k != null && (k.tabKey.wasPressedThisFrame || (open && k.escapeKey.wasPressedThisFrame))) return true;

            var g = Gamepad.current;
            if (g != null && (g.selectButton.wasPressedThisFrame || (open && g.buttonEast.wasPressedThisFrame)))
                return true;

            // Click or tap: the button opens it, anywhere closes it.
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return false;
            return open || (hudGroup.activeSelf &&
                            RectTransformUtility.RectangleContainsScreenPoint(menuButton, p.position.ReadValue(), null));
        }

        /// <summary>The short mission list at the side of the screen.</summary>
        public void SetMissions(Missions missions)
        {
            var text = new System.Text.StringBuilder("MISSIONS");
            foreach (Mission m in missions.Active)
            {
                if (m == null) continue;
                text.Append("\n<size=24>").Append(m.title).Append("   <color=#FFE066>")
                    .Append(m.progress).Append(" / ").Append(m.goal).Append("</color></size>");
            }
            missionText.text = text.ToString();
        }

        public void SetPowerUps(string text) => powerUpText.text = text;

        public void SetBest(int best) => bestText.text = best > 0 ? "BEST  " + best : string.Empty;

        public void SetLevel(int level, string name) => levelText.text = "LEVEL " + (level + 1) + "   " + name;

        /// <summary>Marks on the growth bar (0..1 along it) where each level begins.</summary>
        public void SetLevelTicks(float[] ticks)
        {
            foreach (float t in ticks)
            {
                if (t <= 0f || t >= 1f) continue;
                var go = new GameObject("Tick", typeof(RectTransform));
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(growthBar, false);
                rt.anchorMin = new Vector2(t, 0f);
                rt.anchorMax = new Vector2(t, 1f);
                rt.sizeDelta = new Vector2(4f, 0f);
                var image = go.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0.8f);
                image.raycastTarget = false;
            }
        }

        public void SetScore(int score) => scoreText.text = "Score " + score;
        public void SetLives(int lives) => livesText.text = "Lives " + Mathf.Max(0, lives);
        public void SetGrowth(float t) => growthFill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);

        public void SetTreasure(int found, int total)
        {
            treasureText.text = total > 0 ? "Treasure " + found + "/" + total : string.Empty;
        }

        /// <summary>Big announcement that fades in and out: a small line over a large one.</summary>
        public void Banner(string small, string large)
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerText.text = "<size=40>" + small + "</size>\n" + large;
            bannerText.gameObject.SetActive(true);
            bannerRoutine = StartCoroutine(AnimateBanner());
        }

        IEnumerator AnimateBanner()
        {
            const float duration = 3.2f;
            var rt = bannerText.rectTransform;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                float alpha = Mathf.Clamp01(k * 8f) * Mathf.Clamp01((1f - k) * 4f);
                bannerText.color = new Color(1f, 1f, 1f, alpha);
                rt.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(k * 6f));
                yield return null;
            }

            bannerText.gameObject.SetActive(false);
            bannerRoutine = null;
        }

        public void SetMessage(string message)
        {
            messageText.text = message ?? string.Empty;
            messageText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        /// <summary>Shows the combo multiplier (hidden at x1) and how much time is left to extend it.</summary>
        public void SetCombo(int multiplier, float timeLeft01)
        {
            bool show = multiplier > 1;
            if (comboGroup.activeSelf != show) comboGroup.SetActive(show);

            if (multiplier != shownCombo)
            {
                if (multiplier > shownCombo) comboPunch = 1f;
                shownCombo = multiplier;
                comboText.text = "x" + multiplier + " COMBO";
            }

            comboFill.anchorMax = new Vector2(Mathf.Clamp01(timeLeft01), 1f);
        }

        /// <summary>Dash cooldown: 0 = just used, 1 = ready.</summary>
        public void SetDash(float ready01)
        {
            dashFill.anchorMax = new Vector2(Mathf.Clamp01(ready01), 1f);
            dashImage.color = ready01 > 0.2f ? DashReadyColor : DashChargingColor;
        }

        /// <summary>Frenzy bar: how full it is (or how much frenzy is left) and whether one is running.</summary>
        public void SetFrenzy(float fill01, bool active)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            frenzyFill.anchorMax = new Vector2(Mathf.Clamp01(fill01), 1f);
            frenzyImage.color = active ? Color.Lerp(FrenzyColor, Color.white, pulse * 0.6f) : FrenzyColor;
            frenzyLabel.text = active ? "FRENZY!  EAT EVERYTHING" : "FRENZY";
            frenzyLabel.color = active ? Color.Lerp(Color.white, FrenzyColor, pulse) : Color.white;

            // The wash flickers faster as the frenzy runs out.
            float alpha = 0f;
            if (active)
            {
                bool ending = fill01 < 0.25f;
                alpha = ending ? 0.04f + 0.1f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f)) : 0.07f + 0.04f * pulse;
            }
            frenzyTint.color = new Color(1f, 0.5f, 0.1f, alpha);
        }

        /// <summary>Floating text (e.g. "+30") that pops up at a world position and drifts away.</summary>
        public void Popup(Vector3 worldPosition, string message, Color color, float scale)
        {
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 screen = cam.WorldToScreenPoint(worldPosition);
            if (screen.z <= 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)transform, screen, null, out Vector2 local)) return;

            var text = MakeText(transform, font, "Popup", new Vector2(0.5f, 0.5f), local,
                new Vector2(1000f, 160f), 54, TextAnchor.MiddleCenter);
            text.text = message;
            text.color = color;
            StartCoroutine(AnimatePopup(text, local, scale));
        }

        IEnumerator AnimatePopup(Text text, Vector2 start, float scale)
        {
            const float duration = 0.75f;
            var rt = text.rectTransform;
            Color color = text.color;

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                float rise = 1f - (1f - k) * (1f - k);
                rt.anchoredPosition = start + Vector2.up * (120f * rise);

                // Pop in big, settle, then fade out.
                float pop = k < 0.15f
                    ? Mathf.Lerp(0.4f, 1.3f, k / 0.15f)
                    : Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
                rt.localScale = Vector3.one * (scale * pop);

                color.a = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
                text.color = color;
                yield return null;
            }

            Destroy(text.gameObject);
        }

        /// <summary>Shows the title screen instead of the in-game HUD, or the other way round.</summary>
        public void ShowTitle(bool show)
        {
            titleGroup.SetActive(show);
            hudGroup.SetActive(!show);
            howToGroup.SetActive(false);
        }

        /// <summary>
        /// True on the frame the player clicks / taps NEW GAME or confirms with Enter, Space or a gamepad.
        /// Also opens and closes the how-to-play screen, which swallows input while it is up.
        /// </summary>
        public bool NewGamePressed()
        {
            if (!titleGroup.activeSelf) return false;

            var k = Keyboard.current;
            var g = Gamepad.current;
            var p = Pointer.current;
            bool clicked = p != null && p.press.wasPressedThisFrame;

            if (howToGroup.activeSelf)
            {
                bool close = clicked ||
                             (k != null && (k.escapeKey.wasPressedThisFrame || k.hKey.wasPressedThisFrame ||
                                            k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame ||
                                            k.spaceKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) ||
                             (g != null && (g.buttonEast.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame ||
                                            g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame));
                if (close) howToGroup.SetActive(false);
                return false;
            }

            if ((k != null && k.hKey.wasPressedThisFrame) ||
                (g != null && g.buttonNorth.wasPressedThisFrame) ||
                (clicked && PointerOver(howToButton)))
            {
                howToGroup.SetActive(true);
                return false;
            }

            if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame ||
                              k.spaceKey.wasPressedThisFrame)) return true;

            if (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;

            return clicked && PointerOver(newGameButton);
        }

        static bool PointerOver(RectTransform rect)
        {
            var p = Pointer.current;
            return p != null && RectTransformUtility.RectangleContainsScreenPoint(rect, p.position.ReadValue(), null);
        }

        void Update()
        {
            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            if (comboPunch > 0f && comboText != null)
            {
                comboPunch = Mathf.Max(0f, comboPunch - dt * 5f);
                comboText.rectTransform.localScale = Vector3.one * (1f + 0.5f * comboPunch);
            }

            if (titleGroup == null || !titleGroup.activeSelf) return;

            // Title bobs like it is floating; the button breathes and pops when hovered.
            titleText.anchoredPosition = new Vector2(0f, 300f + Mathf.Sin(t * 1.3f) * 12f);
            titleText.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.9f) * 1.5f);

            bool covered = howToGroup.activeSelf;
            bool hover = !covered && PointerOver(newGameButton);
            float wanted = hover ? 1.12f : 1f + Mathf.Sin(t * 3f) * 0.04f;
            buttonScale = Mathf.Lerp(buttonScale, wanted, 1f - Mathf.Exp(-14f * dt));
            newGameButton.localScale = Vector3.one * buttonScale;
            newGameImage.color = hover ? ButtonHoverColor : ButtonColor;

            bool howToHover = !covered && PointerOver(howToButton);
            howToScale = Mathf.Lerp(howToScale, howToHover ? 1.1f : 1f, 1f - Mathf.Exp(-14f * dt));
            howToButton.localScale = Vector3.one * howToScale;
            howToImage.color = howToHover ? HowToHoverColor : HowToColor;
        }

        // Fish markers. In open 3D water sizes are hard to compare at a distance, so a diamond floats over:
        //   green - a fish you can eat
        //   red   - a fish that can eat you (bigger and brighter when it is close)
        void LateUpdate()
        {
            int used = 0;
            var gm = GameManager.Instance;
            var cam = Camera.main;

            if (gm != null && cam != null && gm.cameraRig != null && gm.State == GameState.Playing &&
                gm.Player != null && gm.Player.IsAlive)
            {
                Fish player = gm.Player;
                var canvasRect = (RectTransform)transform;
                var all = Fish.All;

                for (int i = 0; i < all.Count; i++)
                {
                    Fish f = all[i];
                    if (f == player || !f.IsAlive) continue;

                    bool prey = gm.CanEat(player, f);
                    bool danger = gm.CanEat(f, player);
                    bool spiky = f.Spiky && !prey;
                    if (!prey && !danger && !spiky) continue;

                    bool close = (f.Position - player.Position).magnitude < 4f + 2f * f.Size + 2f * player.Size;

                    Vector3 screen = cam.WorldToScreenPoint(
                        f.Position + Vector3.up * (f.Size * (0.2f + f.bodyHalfHeight)));
                    if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width ||
                        screen.y < 0f || screen.y > Screen.height) continue;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                            canvasRect, screen, null, out Vector2 local)) continue;

                    Image marker = GetMarker(used++);
                    marker.rectTransform.anchoredPosition = local + Vector2.up * 20f;
                    // An anglerfish gives nothing away until it strikes: all you see is its lure.
                    if (f.Trait == FishTrait.Lure && danger && !f.Threatening) continue;

                    if (f.Threatening)
                    {
                        // About to lunge, or lunging: a big marker flashing red and white.
                        bool flash = Mathf.FloorToInt(Time.unscaledTime * 14f) % 2 == 0;
                        marker.rectTransform.sizeDelta = Vector2.one * (flash ? 40f : 32f);
                        marker.color = flash ? Color.white : new Color(1f, 0.15f, 0.1f, 1f);
                    }
                    else if (spiky)
                    {
                        marker.rectTransform.sizeDelta = Vector2.one * 16f;
                        marker.color = new Color(1f, 0.9f, 0.3f, close ? 0.95f : 0.6f);
                    }
                    else if (prey && f.Trait == FishTrait.Poison && !gm.Frenzy)
                    {
                        marker.rectTransform.sizeDelta = Vector2.one * 16f;
                        marker.color = new Color(0.8f, 0.4f, 1f, close ? 0.95f : 0.7f);
                    }
                    else
                    {
                        marker.rectTransform.sizeDelta = Vector2.one * (prey ? 11f : close ? 22f : 14f);
                        marker.color = prey
                            ? new Color(0.4f, 1f, 0.5f, close ? 0.9f : 0.5f)
                            : new Color(1f, 0.25f, 0.2f, close ? 0.95f : 0.55f);
                    }
                }
            }

            for (int i = used; i < markers.Count; i++)
                if (markers[i].gameObject.activeSelf) markers[i].gameObject.SetActive(false);
        }

        Image GetMarker(int index)
        {
            while (markers.Count <= index)
            {
                var rt = MakeRect(markerRoot, "Marker", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 16f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var image = rt.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                markers.Add(image);
            }

            if (!markers[index].gameObject.activeSelf) markers[index].gameObject.SetActive(true);
            return markers[index];
        }

        static RectTransform MakeStretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Dark backing bar with a coloured fill; returns the fill, sized via its anchorMax.x.</summary>
        static RectTransform MakeBar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            Color color, out Image fillImage)
        {
            var bar = MakeRect(parent, name, anchor, position, size);
            var back = bar.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0.45f);
            back.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            var fill = fillGo.GetComponent<RectTransform>();
            fill.SetParent(bar, false);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            fillImage = fillGo.AddComponent<Image>();
            fillImage.color = color;
            fillImage.raycastTarget = false;
            return fill;
        }

        static RectTransform MakeRect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        static Text MakeText(Transform parent, Font font, string name, Vector2 anchor, Vector2 position,
            Vector2 size, int fontSize, TextAnchor alignment)
        {
            var rt = MakeRect(parent, name, anchor, position, size);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0.1f, 0.2f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
