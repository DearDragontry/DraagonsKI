using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Villages
{
    /// <summary>Display, start and pause menu, and the village window with upgrades and tasks.</summary>
    public class Hud : MonoBehaviour
    {
        static readonly string[] JobNames = { "Holz: fällen, spalten, Pfosten setzen", "Ruten: schneiden und flechten", "Lehm: stechen, stampfen, verputzen", "Schilf: schneiden, trocknen, decken" };

        Game game; VisualElement root, menu, village, black, barFill, coldFill, coldBox, banner;
        Label epoch, count, purse, tasks, load, promptText, cross, toast, bannerTitle, bannerText;
        float toastTime, bannerTime; bool confirmNew;

        public bool Paused => menu != null && menu.style.display == DisplayStyle.Flex;
        public bool Open => Paused || (village != null && village.style.display == DisplayStyle.Flex);

        static Color Dark(float a) { var c = Art.Col("black"); c.a = a; return c; }

        public void Init(Game g, bool loaded)
        {
            game = g;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("Panel");
            root = doc.rootVisualElement;
            root.style.color = Art.Col("white"); root.style.fontSize = 20;
            root.style.flexGrow = 1;

            var left = Box(root); left.style.left = 24; left.style.top = 24; left.style.width = 400;
            epoch = Text(left, 24, true); count = Text(left, 18);
            var bar = new VisualElement(); bar.style.height = 12; bar.style.marginTop = 6; bar.style.marginBottom = 6; bar.style.backgroundColor = Dark(0.8f); Round(bar, 6); left.Add(bar);
            barFill = new VisualElement(); barFill.style.height = 12; barFill.style.backgroundColor = Art.Col("ember"); Round(barFill, 6); bar.Add(barFill);
            purse = Text(left, 18);

            var right = Box(root); right.style.right = 24; right.style.top = 24; right.style.width = 400;
            tasks = Text(right, 18);

            var bottom = new VisualElement { pickingMode = PickingMode.Ignore }; bottom.style.position = Position.Absolute; bottom.style.left = 0; bottom.style.right = 0; bottom.style.bottom = 28; bottom.style.alignItems = Align.Center; root.Add(bottom);
            coldBox = new VisualElement(); coldBox.style.width = 260; coldBox.style.height = 10; coldBox.style.marginBottom = 8; coldBox.style.backgroundColor = Dark(0.7f); Round(coldBox, 5); bottom.Add(coldBox);
            coldFill = new VisualElement(); coldFill.style.height = 10; coldFill.style.backgroundColor = Art.Col("day"); Round(coldFill, 5); coldBox.Add(coldFill);
            load = Text(bottom, 20); load.style.backgroundColor = Dark(0.6f); Pad(load, 8, 18); Round(load, 10);

            cross = Text(root, 26); Center(cross, 50); cross.text = "+";
            promptText = Text(root, 22); Center(promptText, 57);
            toast = Text(root, 22); Center(toast, 74);
            var top = new VisualElement { pickingMode = PickingMode.Ignore }; top.style.position = Position.Absolute; top.style.left = top.style.right = 0; top.style.top = Length.Percent(14); top.style.alignItems = Align.Center; root.Add(top);
            banner = Box(top); banner.style.position = Position.Relative; banner.style.maxWidth = 960; banner.style.alignItems = Align.Center; banner.style.opacity = 0;
            bannerTitle = Text(banner, 44, true); bannerText = Text(banner, 22); bannerTitle.style.unityTextAlign = bannerText.style.unityTextAlign = TextAnchor.UpperCenter;
            foreach (var l in new[] { promptText, toast, cross }) { l.style.textShadow = new TextShadow { color = Dark(0.9f), offset = new Vector2(1, 2), blurRadius = 4 }; }

            village = Screen(); menu = Screen(); village.style.display = DisplayStyle.None;
            black = new VisualElement { pickingMode = PickingMode.Ignore }; black.style.position = Position.Absolute; black.style.left = black.style.right = black.style.top = black.style.bottom = 0; root.Add(black);
            BuildMenu(true, loaded);
            SetCursor();
            if (ShotRun.Requested) Close();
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
        void BuildMenu(bool start, bool canContinue)
        {
            var c = Card(menu, 620);
            Text(c, 38, true).text = "How they build the Villages";
            Text(c, 20).text = start ? "Baue ein Steinzeitdorf, Teil für Teil." : Plans.EpochNames[Mathf.Min(game.V.Epoch, 3)] + " · " + game.V.Placed + " von " + game.V.Total + " Teilen";
            Btn(c, start && !canContinue ? "Spiel starten" : "Weiterspielen", Close);
            if (!start || canContinue)
                Btn(c, confirmNew ? "Wirklich neu anfangen? Das alte Dorf wird als Datei aufgehoben." : "Neues Dorf", () => { if (confirmNew) game.NewGame(); else { confirmNew = true; BuildMenu(start, canContinue); } });
            if (!start)
            {
                Btn(c, "Festgesteckt? Zurück zum Feuer", () => { game.player.Teleport(Game.Spawn, 180); Close(); });
                Btn(c, "Speichern", () => { game.Save(); Toast("Gespeichert"); Close(); });
            }
            Slider(c, "Mausempfindlichkeit", 0.2f, 3, game.sensitivity, v => { game.sensitivity = v; PlayerPrefs.SetFloat("sensitivity", v); });
            Slider(c, "Lautstärke", 0, 1, AudioListener.volume, v => { AudioListener.volume = v; PlayerPrefs.SetFloat("volume", v); });
            var help = Text(c, 18); help.style.marginTop = 14;
            help.text = "WASD laufen · Leertaste springen\nLinke Maustaste halten: ernten, ablegen, nehmen, einsetzen\nRechte Maustaste halten: am Werkplatz mithelfen\nQ Last ablegen · Tab Dorf verwalten · Esc Menü";
            Btn(c, "Beenden", Application.Quit);
            menu.style.display = DisplayStyle.Flex;
            Time.timeScale = 0;
        }

        static void Slider(VisualElement parent, string label, float min, float max, float value, System.Action<float> changed)
        {
            var s = new Slider(label, min, max) { value = value };
            s.style.marginTop = 12; s.labelElement.style.color = Art.Col("white"); s.labelElement.style.minWidth = 230;
            s.RegisterValueChangedCallback(e => changed(e.newValue)); parent.Add(s);
        }

        public void Escape()
        {
            if (village.style.display == DisplayStyle.Flex || Paused) Close();
            else { confirmNew = false; BuildMenu(false, true); SetCursor(); }
        }

        void Close()
        {
            menu.style.display = village.style.display = DisplayStyle.None;
            Time.timeScale = 1; confirmNew = false;
            SetCursor();
        }

        void SetCursor()
        {
            Cursor.lockState = Open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = Open;
        }
        void OnApplicationFocus(bool focus) { if (focus && root != null) SetCursor(); }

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
        public void Toast(string text) { toast.text = text; toastTime = 4; }
        public void Banner(string title, string text, float seconds = 6) { bannerTitle.text = title; bannerText.text = text; bannerText.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex; bannerTime = seconds; }
        public void Fade(float a) { black.style.backgroundColor = Dark(a); }

        void Update()
        {
            if (game == null) return;
            var v = game.V;
            int e = Mathf.Min(v.Epoch, Plans.EpochNames.Length - 1);
            epoch.text = Plans.EpochNames[e] + "\n" + Plans.EpochYears[e];
            count.text = v.Placed + " von " + v.Total + " Teilen (" + v.Placed * 100 / v.Total + " %)";
            barFill.style.width = Length.Percent(100f * v.Placed / v.Total);
            purse.text = v.Shells + " Muscheln · " + v.Population + " Bewohner" + (v.Idle > 0 ? " · " + v.Idle + " frei [Tab]" : "");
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
            var sb = new StringBuilder("Als Nächstes:");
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
