using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Villages
{
    public enum Page { Title, Pause, Settings, Help, Saves }

    /// <summary>Display, title and pause menu, settings, and the village window with upgrades and tasks.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly string[] JobNames = { "Holz: fällen, spalten, Pfosten setzen", "Ruten: schneiden und flechten", "Lehm: stechen, stampfen, verputzen", "Schilf: schneiden, trocknen, decken" };

        Game game; VisualElement root, play, menu, village, black, barFill, coldFill, coldBox, banner;
        Label epoch, count, purse, tasks, load, promptText, cross, toast, bannerTitle, bannerText;
        float toastTime, bannerTime; bool hasSave;
        Page page; int tab, binding = -1, bindFrame, clearing = -1;

        /// <summary>True until the player enters the village.</summary>
        public bool Title { get; private set; } = true;

        public bool Paused => menu != null && menu.style.display == DisplayStyle.Flex;
        public bool Open => Paused || (village != null && village.style.display == DisplayStyle.Flex);

        static Color Dark(float a) { var c = Art.Col("black"); c.a = a; return c; }

        public void Init(Game g, bool loaded)
        {
            game = g; hasSave = loaded;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Instantiate(Resources.Load<PanelSettings>("Panel"));
            root = doc.rootVisualElement;
            root.style.color = Art.Col("white"); root.style.fontSize = 20;
            root.style.flexGrow = 1;

            play = new VisualElement { pickingMode = PickingMode.Ignore }; play.style.position = Position.Absolute; play.style.left = play.style.right = play.style.top = play.style.bottom = 0; root.Add(play);
            var left = Box(play); left.style.left = 24; left.style.top = 24; left.style.width = 400;
            epoch = Text(left, 24, true); count = Text(left, 18);
            var bar = new VisualElement(); bar.style.height = 12; bar.style.marginTop = 6; bar.style.marginBottom = 6; bar.style.backgroundColor = Dark(0.8f); Round(bar, 6); left.Add(bar);
            barFill = new VisualElement(); barFill.style.height = 12; barFill.style.backgroundColor = Art.Col("ember"); Round(barFill, 6); bar.Add(barFill);
            purse = Text(left, 18);

            var right = Box(play); right.style.right = 24; right.style.top = 24; right.style.width = 400;
            tasks = Text(right, 18);

            var bottom = new VisualElement { pickingMode = PickingMode.Ignore }; bottom.style.position = Position.Absolute; bottom.style.left = 0; bottom.style.right = 0; bottom.style.bottom = 28; bottom.style.alignItems = Align.Center; play.Add(bottom);
            coldBox = new VisualElement(); coldBox.style.width = 260; coldBox.style.height = 10; coldBox.style.marginBottom = 8; coldBox.style.backgroundColor = Dark(0.7f); Round(coldBox, 5); bottom.Add(coldBox);
            coldFill = new VisualElement(); coldFill.style.height = 10; coldFill.style.backgroundColor = Art.Col("day"); Round(coldFill, 5); coldBox.Add(coldFill);
            load = Text(bottom, 20); load.style.backgroundColor = Dark(0.6f); Pad(load, 8, 18); Round(load, 10);

            cross = Text(play, 26); Center(cross, 50); cross.text = "+";
            promptText = Text(play, 22); Center(promptText, 57);
            toast = Text(play, 22); Center(toast, 74);
            var top = new VisualElement { pickingMode = PickingMode.Ignore }; top.style.position = Position.Absolute; top.style.left = top.style.right = 0; top.style.top = Length.Percent(14); top.style.alignItems = Align.Center; play.Add(top);
            banner = Box(top); banner.style.position = Position.Relative; banner.style.maxWidth = 960; banner.style.alignItems = Align.Center; banner.style.opacity = 0;
            bannerTitle = Text(banner, 44, true); bannerText = Text(banner, 22); bannerTitle.style.unityTextAlign = bannerText.style.unityTextAlign = TextAnchor.UpperCenter;
            foreach (var l in new[] { promptText, toast, cross }) { l.style.textShadow = new TextShadow { color = Dark(0.9f), offset = new Vector2(1, 2), blurRadius = 4 }; }

            village = Screen(); menu = Screen(); village.style.display = DisplayStyle.None;
            black = new VisualElement { pickingMode = PickingMode.Ignore }; black.style.position = Position.Absolute; black.style.left = black.style.right = black.style.top = black.style.bottom = 0; root.Add(black);
            ScaleUi();
            Show(Page.Title);
        }

        // ---------- Bausteine ----------
        static void Round(VisualElement e, float r) { e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; }
        static void Pad(VisualElement e, float v, float h) { e.style.paddingTop = e.style.paddingBottom = v; e.style.paddingLeft = e.style.paddingRight = h; }
        static VisualElement Box(VisualElement parent)
        {
            var b = new VisualElement { pickingMode = PickingMode.Ignore };
            b.style.position = Position.Absolute; b.style.backgroundColor = Dark(0.62f); Pad(b, 14, 18); Round(b, 12); parent.Add(b);
            return b;
        }
        static Label Text(VisualElement parent, float size, bool bold = false)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.whiteSpace = WhiteSpace.Normal; if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold; parent.Add(l);
            return l;
        }
        static void Center(Label l, float top) { l.style.position = Position.Absolute; l.style.left = Length.Percent(15); l.style.right = Length.Percent(15); l.style.top = Length.Percent(top); l.style.unityTextAlign = TextAnchor.UpperCenter; if (top == 50) l.style.marginTop = -18; }
        VisualElement Screen()
        {
            var s = new VisualElement(); s.style.position = Position.Absolute; s.style.left = s.style.right = s.style.top = s.style.bottom = 0;
            s.style.alignItems = Align.Center; s.style.justifyContent = Justify.Center; s.style.backgroundColor = Dark(0.55f); root.Add(s);
            return s;
        }
        static VisualElement Card(VisualElement screen, float width)
        {
            screen.Clear();
            var c = new ScrollView(); c.style.width = width; c.style.maxHeight = Length.Percent(92); c.style.backgroundColor = Dark(0.92f); Pad(c, 26, 32); Round(c, 16); screen.Add(c);
            return c;
        }
        static Button Btn(VisualElement parent, string text, System.Action click, bool enabled = true)
        {
            var b = new Button(() => { Sfx.Play("wood", 0.5f); click(); }) { text = text };
            b.style.fontSize = 22; Pad(b, 10, 18); b.style.marginTop = 8; Round(b, 8);
            b.style.backgroundColor = Art.Col(enabled ? "oak" : "stoneDark"); b.style.color = Art.Col("white"); b.SetEnabled(enabled); parent.Add(b);
            return b;
        }

        // ---------- Menü ----------
        /// <summary>Opens a menu page.</summary>
        public void Show(Page p, int settingsTab = 0)
        {
            page = p; tab = settingsTab; binding = clearing = -1;
            if (p == Page.Title) { Title = true; game.player.ShowHands(false); }
            BuildMenu();
            village.style.display = DisplayStyle.None; menu.style.display = DisplayStyle.Flex;
            play.style.display = Title ? DisplayStyle.None : DisplayStyle.Flex;
            Time.timeScale = Title ? 1 : 0;
            SetCursor();
        }

        void BuildMenu()
        {
            menu.style.alignItems = page == Page.Title ? Align.FlexStart : Align.Center;
            menu.style.paddingLeft = page == Page.Title ? 90 : 0;
            menu.style.backgroundColor = Dark(page == Page.Title ? 0.1f : 0.55f);
            var c = Card(menu, page == Page.Settings || page == Page.Saves ? 860 : 620);
            if (page == Page.Title) TitlePage(c); else if (page == Page.Pause) PausePage(c); else if (page == Page.Help) HelpPage(c); else if (page == Page.Saves) SavesPage(c); else SettingsPage(c);
        }

        string Progress => Plans.EpochNames[Mathf.Min(game.V.Epoch, 3)] + " · " + game.V.Placed + " von " + game.V.Total + " Teilen";

        void TitlePage(VisualElement c)
        {
            Text(c, 40, true).text = "How they build the Villages";
            Text(c, 20).text = hasSave ? Progress + "\n" + game.SaveNote : "Baue ein Steinzeitdorf, Teil für Teil.";
            Btn(c, hasSave ? "Weiterspielen" : "Spiel starten", Close);
            if (hasSave) Btn(c, "Neues Dorf", () => { int free = Game.FreeSlot(); if (free < 0) Show(Page.Saves); else game.Play(free); });
            Btn(c, "Spielstände", () => Show(Page.Saves));
            Btn(c, "Einstellungen", () => Show(Page.Settings));
            Btn(c, "So wird gespielt", () => Show(Page.Help));
            Btn(c, "Beenden", Application.Quit);
        }

        void PausePage(VisualElement c)
        {
            Text(c, 38, true).text = "Pause";
            Text(c, 20).text = Progress + (game.SaveNote == "" ? "" : "\n" + game.SaveNote);
            Btn(c, "Weiterspielen", Close);
            Btn(c, "Speichern", () => { game.Save(); BuildMenu(); });
            Btn(c, "Einstellungen", () => Show(Page.Settings));
            Btn(c, "So wird gespielt", () => Show(Page.Help));
            Btn(c, "Festgesteckt? Zurück zum Feuer", () => { game.player.Teleport(Game.Spawn, 180); Close(); });
            Btn(c, "Speichern und zum Titelbild", game.ToTitle);
            Btn(c, "Speichern und beenden", Application.Quit);
        }

        void SavesPage(VisualElement c)
        {
            Text(c, 34, true).text = "Spielstände";
            Text(c, 18).text = Game.FreeSlot() < 0 ? "Alle Plätze sind belegt. Leere einen Platz für ein neues Dorf." : "Jedes Dorf hat seinen eigenen Platz und speichert dort von selbst.";
            for (int i = 0; i < Game.Slots; i++)
            {
                int slot = i; string info = game.Describe(i);
                var row = Row(c, "Platz " + (i + 1) + (i == Options.I.slot && info != null ? " (zuletzt gespielt)" : "") + "\n" + (info ?? "leer")); row.style.marginTop = 14;
                Btn(row, info == null ? "Neues Dorf" : "Spielen", () => game.Play(slot)).style.marginTop = 0;
                if (info == null) continue;
                var b = Btn(row, clearing == i ? "Wirklich leeren?" : "Leeren", () =>
                {
                    if (clearing != slot) { clearing = slot; BuildMenu(); return; }
                    game.Clear(slot); clearing = -1;
                    if (slot == Options.I.slot) game.ToTitle(); else BuildMenu();
                });
                b.style.marginTop = 0; b.style.marginLeft = 8; if (clearing == i) b.style.backgroundColor = Art.Col("clay");
            }
            Text(c, 18).text = "Ein geleertes Dorf wird nicht gelöscht, sondern im Spielordner als „alt_dorf…“ aufgehoben.";
            Btn(c, "Zurück", Back);
        }

        void HelpPage(VisualElement c)
        {
            string K(Act a) => Options.KeyName(a);
            Text(c, 34, true).text = "So wird gespielt";
            var t = Text(c, 20); t.style.marginTop = 10;
            t.text = "1. Fälle Bäume und schneide Schilf: " + K(Act.Use) + " halten.\n"
                + "2. Trage das Material zum leuchtenden Bauplan und setze es dort mit derselben Taste ein.\n"
                + "3. Ab den ersten Bauern machst du an Werkplätzen Pfosten, Strohlehm und Reetbündel. Lege Material ab und hilf mit: " + K(Act.Help) + " halten.\n"
                + "4. In fertige Häuser ziehen Bewohner ein. Gib ihnen Aufgaben und kaufe Verbesserungen: " + K(Act.Village) + ".\n"
                + "5. Wird dir kalt, wärme dich am Feuer oder in einem fertigen Haus.\n\n"
                + "Laufen: " + K(Act.Forward) + " " + K(Act.Left) + " " + K(Act.Back) + " " + K(Act.Right) + "   ·   Springen: " + K(Act.Jump) + "\nLast ablegen: " + K(Act.Drop) + "   ·   Menü: Esc";
            Btn(c, "Zurück", Back);
        }

        void SettingsPage(VisualElement c)
        {
            var o = Options.I;
            Text(c, 34, true).text = "Einstellungen";
            var tabs = new VisualElement(); tabs.style.flexDirection = FlexDirection.Row; tabs.style.marginBottom = 8; c.Add(tabs);
            string[] names = { "Grafik", "Ton", "Steuerung" };
            for (int i = 0; i < names.Length; i++)
            {
                int k = i; var b = Btn(tabs, names[i], () => { tab = k; binding = -1; BuildMenu(); });
                b.style.flexGrow = 1; b.style.flexBasis = 0; if (i == tab) { b.style.backgroundColor = Art.Col("ember"); b.style.color = Art.Col("black"); }
            }
            if (tab == 0)
            {
                var sizes = new List<Vector2Int> { Vector2Int.zero };
                foreach (var r in UnityEngine.Screen.resolutions) { var s = new Vector2Int(r.width, r.height); if (!sizes.Contains(s)) sizes.Add(s); }
                var own = new Vector2Int(o.width, o.height); if (!sizes.Contains(own)) sizes.Add(own);
                Choice(c, "Anzeige", new[] { "Vollbild", "Fenster" }, o.window ? 1 : 0, i => { o.window = i == 1; Options.ApplyScreen(); });
                Choice(c, "Auflösung", sizes.ConvertAll(s => s.x == 0 ? "Automatisch" : s.x + " × " + s.y).ToArray(), sizes.IndexOf(own), i => { o.width = sizes[i].x; o.height = sizes[i].y; Options.ApplyScreen(); });
                Choice(c, "Qualität", Options.Qualities, o.quality, i => { o.quality = i; Options.Apply(); });
                Switch(c, "VSync (kein Zerreißen)", o.vsync, v => { o.vsync = v; Options.Apply(); BuildMenu(); });
                Choice(c, "Höchste Bildrate", o.vsync ? new[] { "wie Bildschirm" } : Options.FpsNames, o.vsync ? 0 : o.fps, i => { if (!o.vsync) { o.fps = i; Options.Apply(); } });
                Slider(c, "Sichtfeld", 60, 100, o.fov, v => { o.fov = v; Options.Apply(); }, v => Mathf.RoundToInt(v) + "°");
                Choice(c, "Größe der Anzeigen", Options.ScaleNames, o.uiScale, i => { o.uiScale = i; ScaleUi(); });
            }
            else if (tab == 1)
            {
                Slider(c, "Gesamtlautstärke", 0, 1, o.master, v => { o.master = v; Options.Apply(); }, Percent);
                Slider(c, "Musik", 0, 1, o.music, v => o.music = v, Percent);
                Slider(c, "Arbeit und Bewohner", 0, 1, o.effects, v => o.effects = v, Percent);
                Slider(c, "Natur und Feuer", 0, 1, o.ambience, v => o.ambience = v, Percent);
            }
            else
            {
                Slider(c, "Mausempfindlichkeit", 0.2f, 3, o.sensitivity, v => o.sensitivity = v, v => v.ToString("0.0"));
                Switch(c, "Maus hoch und runter umkehren", o.invertY, v => o.invertY = v);
                Switch(c, "Kopfwackeln beim Laufen", o.headBob, v => o.headBob = v);
                Text(c, 18).text = "Klicke auf eine Taste, um sie zu ändern. Ist die neue schon vergeben, tauschen beide.";
                for (int i = 0; i < Options.ActNames.Length; i++)
                {
                    int act = i;
                    var b = Btn(Row(c, Options.ActNames[i]), binding == i ? "Taste drücken …" : Options.KeyName((Act)i), () => { binding = act; bindFrame = Time.frameCount; BuildMenu(); });
                    b.style.marginTop = 0; b.style.width = 260; b.focusable = false;   // sonst löst Leertaste den Knopf gleich wieder aus
                    if (binding == i) { b.style.backgroundColor = Art.Col("ember"); b.style.color = Art.Col("black"); }
                }
            }
            Btn(c, "Alles auf Standard", () => { Options.Reset(); ScaleUi(); BuildMenu(); }).style.marginTop = 18;
            Btn(c, "Zurück", Back);
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100) + " %";
        void ScaleUi() => GetComponent<UIDocument>().panelSettings.referenceResolution = Options.I.UiSize;

        /// <summary>A value to step through with two arrows.</summary>
        static void Choice(VisualElement parent, string label, string[] names, int index, System.Action<int> set)
        {
            var row = Row(parent, label); Label value = null;
            void Step(int d) { index = (index + d + names.Length) % names.Length; value.text = names[index]; set(index); }
            Btn(row, "<", () => Step(-1), names.Length > 1).style.marginTop = 0;
            value = Text(row, 20); value.text = names[index]; value.style.width = 220; value.style.unityTextAlign = TextAnchor.MiddleCenter;
            Btn(row, ">", () => Step(1), names.Length > 1).style.marginTop = 0;
        }
        static void Switch(VisualElement parent, string label, bool on, System.Action<bool> set) => Choice(parent, label, new[] { "Aus", "An" }, on ? 1 : 0, i => set(i == 1));

        static void Slider(VisualElement parent, string label, float min, float max, float value, System.Action<float> changed, System.Func<float, string> show)
        {
            var row = Row(parent, label);
            var s = new Slider(min, max) { value = value }; s.style.width = 300; row.Add(s);
            s.style.height = s[0].style.height = s[0][0].style.height = 24;   // sonst ist die Fläche zum Klicken 0 hoch
            var number = Text(row, 20); number.text = show(value); number.style.width = 80; number.style.unityTextAlign = TextAnchor.MiddleRight;
            s.RegisterValueChangedCallback(e => { changed(e.newValue); number.text = show(e.newValue); });
        }

        /// <summary>Leaves settings or help and returns to the page before.</summary>
        void Back() { Options.Save(); Show(Title ? Page.Title : Page.Pause); }

        public void Escape()
        {
            if (binding >= 0) { binding = -1; BuildMenu(); }
            else if (Paused && page != Page.Pause) { if (page != Page.Title) Back(); }
            else if (Open) Close();
            else Show(Page.Pause);
        }

        /// <summary>Closes every window and goes on playing.</summary>
        public void Close()
        {
            menu.style.display = village.style.display = DisplayStyle.None; play.style.display = DisplayStyle.Flex;
            Time.timeScale = 1;
            if (Title) { Title = false; game.Begin(); }
            SetCursor();
        }

        void SetCursor()
        {
            Cursor.lockState = Open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Open;
        }
        void OnApplicationFocus(bool focus)
        {
            if (root == null) return;
            if (focus) SetCursor(); else if (!Open && !ShotRun.Requested && !Probe.Requested) Show(Page.Pause);
        }

        // ---------- Dorf ----------
        public void ToggleVillage()
        {
            if (Paused) return;
            if (Open) { Close(); return; }
            BuildVillage();
            village.style.display = DisplayStyle.Flex;
            SetCursor();
        }

        void BuildVillage()
        {
            var v = game.V;
            var c = Card(village, 860);
            Text(c, 32, true).text = "Dein Dorf";
            Text(c, 20).text = v.Shells + " Muscheln · Kraft " + v.Strength + " · du trägst bis zu " + v.Capacity + " Teile";
            Text(c, 24, true).text = "Bewohner: " + v.Population + ", davon frei: " + v.Idle;
            if (v.Population == 0) Text(c, 18).text = "Baue eine Hütte fertig, dann ziehen die ersten Bewohner ein.";
            for (int j = 0; j < v.jobs.Length && v.Population > 0; j++)
            {
                int job = j;
                var row = Row(c, JobNames[j] + ": " + v.jobs[j]);
                Btn(row, "−", () => Assign(job, -1), v.jobs[j] > 0).style.marginTop = 0;
                Btn(row, "+", () => Assign(job, 1), v.Idle > 0).style.marginTop = 0;
            }
            Text(c, 24, true).text = "Verbesserungen";
            for (int i = 0; i < v.B.upgrades.Length; i++)
            {
                int up = i; var u = v.B.upgrades[i];
                var row = Row(c, u.name + " " + v.upgrades[i] + "/" + u.max + "\n" + u.text);
                bool locked = v.Placed < u.unlock, max = v.upgrades[i] >= u.max;
                Btn(row, max ? "Fertig" : locked ? "ab " + u.unlock + " Teilen" : v.Price(i) + " Muscheln", () => { if (game.V.Buy(up)) Sfx.Play("buy"); BuildVillage(); }, v.CanBuy(i)).style.marginTop = 0;
            }
            Btn(c, "Schließen", Close);
        }

        static VisualElement Row(VisualElement parent, string text)
        {
            var r = new VisualElement(); r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.marginTop = 6; parent.Add(r);
            var l = Text(r, 18); l.text = text; l.style.flexGrow = 1; l.style.flexShrink = 1;
            return r;
        }

        void Assign(int job, int delta) { if (game.V.Assign(job, delta)) game.SyncVillagers(); BuildVillage(); }

        // ---------- laufende Anzeige ----------
        /// <summary>Shows or hides everything over the running game, used by the picture run.</summary>
        public void ShowPlay(bool on) => play.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        public void Toast(string text) { toast.text = text; toastTime = 4; }
        public void Banner(string title, string text, float seconds = 6) { bannerTitle.text = title; bannerText.text = text; bannerText.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex; bannerTime = seconds; }
        public void Fade(float a) { black.style.backgroundColor = Dark(a); }

        void Update()
        {
            if (game == null) return;
            if (binding >= 0 && Time.frameCount > bindFrame)
            {
                int code = Options.AnyPressed();
                if (code >= 0) { Options.I.Bind((Act)binding, code); binding = -1; BuildMenu(); }
            }
            var v = game.V;
            int e = Mathf.Min(v.Epoch, Plans.EpochNames.Length - 1);
            epoch.text = Plans.EpochNames[e] + "\n" + Plans.EpochYears[e];
            count.text = v.Placed + " von " + v.Total + " Teilen (" + v.Placed * 100 / v.Total + " %)";
            barFill.style.width = Length.Percent(100f * v.Placed / v.Total);
            purse.text = v.Shells + " Muscheln · " + v.Population + " Bewohner" + (v.Idle > 0 ? " · " + v.Idle + " frei [" + Options.KeyName(Act.Village) + "]" : "");
            if (Time.frameCount % 10 == 0) tasks.text = Tasks(v);
            var sb = new StringBuilder();
            for (int i = 0; i < v.carry.Length; i++) if (v.carry[i] > 0) sb.Append(sb.Length > 0 ? " · " : "").Append(v.carry[i]).Append(" ").Append(Names.Of((Item)i));
            load.text = (sb.Length > 0 ? sb.ToString() : "Hände leer") + "  (" + v.Carried + "/" + v.Capacity + ")";
            coldBox.style.visibility = game.player.cold > 0.3f ? Visibility.Visible : Visibility.Hidden;
            coldFill.style.width = Length.Percent(game.player.cold * 100);
            promptText.text = Open ? "" : game.player.prompt ?? (game.player.cold > 0.75f ? "Dir ist sehr kalt. Geh ans Feuer oder in ein fertiges Haus." : "");
            cross.style.visibility = Open ? Visibility.Hidden : Visibility.Visible;
            toastTime -= Time.unscaledDeltaTime; bannerTime -= Time.unscaledDeltaTime;
            toast.style.opacity = Mathf.Clamp01(toastTime); banner.style.opacity = Open ? 0 : Mathf.Clamp01(bannerTime);
        }

        static string Tasks(Village v)
        {
            if (v.Won) return "Alle Bauten sind fertig.";
            var sb = new StringBuilder();
            if (v.Placed < 4) sb.Append("Fälle eine Birke (").Append(Options.KeyName(Act.Use)).Append(" halten) und trage die Stämme zum leuchtenden Bauplan.\n\n");
            sb.Append("Als Nächstes:");
            foreach (var s in v.sites)
            {
                if (!v.Active(s) || s.Complete) continue;
                int phase = s.Phase, open = 0; Item item = 0;
                for (int i = 0; i < s.done.Length; i++) if (s.IsOpen(i)) { open++; item = s.plan.slots[i].item; }
                sb.Append("\n\n").Append(s.plan.name).Append(" (").Append(s.DoneCount * 100 / s.done.Length).Append(" %)\n")
                  .Append(s.plan.phases[phase]).Append(": noch ").Append(open).Append(" × ").Append(Names.Of(item));
            }
            return sb.ToString();
        }
    }
}
