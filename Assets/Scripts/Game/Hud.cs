using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;
using static Villages.Lang;

namespace Villages
{
    public enum Page { Title, Pause, Settings, Help, Saves, Friends, Credits }

    /// <summary>Display, title and pause menu, settings, and the village window with upgrades and tasks.</summary>
    public class Hud : MonoBehaviour
    {
        public static readonly (string icon, string name, string text)[] Jobs = { ("log", "Wood", "fell, split, set posts"), ("rods", "Rods", "cut and weave"), ("clay", "Clay", "dig, tread, plaster"), ("reed", "Reed", "cut, dry, thatch"), ("stone", "Stone", "gather, set bases and stairs"), ("grain", "Farming", "reap fields, bring grain to the oven"), ("metal", "Metal", "break ore, smelt, forge") };

        Game game; VisualElement bubbles, root, play, menu, village, build, map, black, tasks, load, coldBox, banner, cross, prompt, keys;
        Label nextTitle, chill, epoch, years, count, shells, people, toast, bannerTitle, bannerText;
        StakeBar bar, cold;
        float toastTime, bannerTime; bool hasSave, enter; string tasksShown, loadShown, promptShown = "", keysShown;
        Page page; int tab, binding = -1, bindFrame, clearing = -1;

        /// <summary>True until the player enters the village.</summary>
        public bool Title { get; private set; } = true;

        public bool Paused => menu != null && menu.style.display == DisplayStyle.Flex;
        public bool Open => Paused || (village != null && (village.style.display == DisplayStyle.Flex || build.style.display == DisplayStyle.Flex || map.style.display == DisplayStyle.Flex));

        static Color Dark(float a) { var c = Look.Ink * 0.45f; c.a = a; return c; }

        public void Init(Game g, bool loaded)
        {
            game = g; hasSave = loaded;
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Instantiate(Resources.Load<PanelSettings>("Panel"));
            root = doc.rootVisualElement;
            root.style.color = Look.Linen; root.style.fontSize = 23; Look.Letters(root, false);
            root.style.flexGrow = 1;

            play = Full(new VisualElement { pickingMode = PickingMode.Ignore }); root.Add(play); bubbles = Full(new VisualElement { pickingMode = PickingMode.Ignore }); play.Add(bubbles);
            var left = Sign(play, 390); left.style.left = 28; signs.Add(left);
            epoch = Text(left, 29, true); years = Text(left, 20); years.style.color = Look.Dim;
            bar = new StakeBar(22); bar.style.marginTop = 8; bar.style.marginBottom = 4; left.Add(bar);
            count = Text(left, 21);
            var purse = Row(left, 8); Look.Icon(purse, "shell", 32); shells = Text(purse, 26, true); shells.style.marginRight = 26; Look.Icon(purse, "people", 32); people = Text(purse, 21); people.style.flexShrink = 1;

            var taskBox = Sign(play, 390); taskBox.style.right = 28; signs.Add(taskBox);
            nextTitle = Text(taskBox, 29, true); tasks = new VisualElement { pickingMode = PickingMode.Ignore }; taskBox.Add(tasks);

            var bottom = Across(play); bottom.style.bottom = 26;
            coldBox = Row(bottom, 0); coldBox.style.marginBottom = 10; chill = Text(coldBox, 21, true); chill.style.marginRight = 12;
            cold = new StakeBar(18, "day"); cold.style.width = 264; coldBox.Add(cold);
            load = Row(bottom, 0); Pad(load, 9, 22); Look.Paint(load, (p, w, h) => Look.Board(p, w, h, Look.Slab, 4));

            cross = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) =>
            {
                foreach (var (size, colour) in new[] { (7f, new Color(0, 0, 0, 0.5f)), (4.5f, Look.Linen) })
                { p.fillColor = colour; p.BeginPath(); p.MoveTo(new Vector2(w / 2, h / 2 - size)); p.LineTo(new Vector2(w / 2 + size, h / 2)); p.LineTo(new Vector2(w / 2, h / 2 + size)); p.LineTo(new Vector2(w / 2 - size, h / 2)); p.ClosePath(); p.Fill(); }
            });
            cross.style.position = Position.Absolute; cross.style.left = cross.style.top = Length.Percent(50); cross.style.width = cross.style.height = 16; cross.style.marginLeft = cross.style.marginTop = -8; play.Add(cross);
            prompt = Note(56, 3).parent; prompt.Clear(); prompt.style.alignItems = Align.Center; toast = Note(74, 8);
            keys = Sign(play, 232); Pad(keys, 9, 14); keys.style.left = 28; keys.style.top = StyleKeyword.Auto; keys.style.bottom = 24; signs.Add(keys);
            var top = Across(play); top.style.top = Length.Percent(11);
            banner = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.House(p, w, h, 54)); banner.style.maxWidth = 1000; banner.style.paddingTop = 72; banner.style.paddingBottom = 26; banner.style.paddingLeft = banner.style.paddingRight = 74; banner.style.alignItems = Align.Center; banner.style.opacity = 0; top.Add(banner);
            bannerTitle = Text(banner, 44, true); bannerText = Text(banner, 24); bannerTitle.style.unityTextAlign = bannerText.style.unityTextAlign = TextAnchor.UpperCenter;

            village = Screen(); build = Screen(); map = Screen(); menu = Screen(); village.style.display = build.style.display = map.style.display = DisplayStyle.None;
            black = Full(new VisualElement { pickingMode = PickingMode.Ignore }); root.Add(black);
            Scale(); Relabel();
            Show(Page.Title);
        }

        // ---------- Bausteine ----------
        static void Pad(VisualElement e, float v, float h) { e.style.paddingTop = e.style.paddingBottom = v; e.style.paddingLeft = e.style.paddingRight = h; }
        static VisualElement Full(VisualElement e) { e.style.position = Position.Absolute; e.style.left = e.style.right = e.style.top = e.style.bottom = 0; return e; }
        static VisualElement Across(VisualElement parent)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.left = e.style.right = 0; e.style.alignItems = Align.Center; parent.Add(e);
            return e;
        }
        /// <summary>A board of the running display in an upper corner.</summary>
        static VisualElement Sign(VisualElement parent, float width)
        {
            var e = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Board(p, w, h, Look.Fade(Look.Wall, 0.9f), 6));
            e.style.position = Position.Absolute; e.style.top = 24; e.style.width = width; Pad(e, 14, 24); parent.Add(e);
            return e;
        }
        /// <summary>A short line over the game that brings its own board.</summary>
        Label Note(float top, float seed)
        {
            var row = Across(play); row.style.top = Length.Percent(top);
            var board = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Board(p, w, h, Look.Fade(Look.Wall, 0.85f), seed)); board.style.maxWidth = 900; Pad(board, 8, 24); row.Add(board);
            var l = Text(board, 24); l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }
        static Label Text(VisualElement parent, float size, bool hewn = false)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.whiteSpace = WhiteSpace.Normal; Pad(l, 0, 0); if (hewn) Look.Letters(l, true); parent.Add(l);
            return l;
        }
        static Label Small(VisualElement parent, string text) { var l = Text(parent, 21); l.text = text; l.style.color = Look.Dim; return l; }
        VisualElement Screen()
        {
            var s = Full(new VisualElement()); s.style.alignItems = Align.Center; s.style.justifyContent = Justify.Center; s.style.backgroundColor = Dark(0.6f); root.Add(s);
            return s;
        }

        /// <summary>A window as a house front. Returns what stands under the roof: the part that scrolls, and the front itself for a fixed row below it.</summary>
        (VisualElement body, VisualElement front) House(VisualElement screen, float width, string title)
        {
            var old = screen.Q<ScrollView>(); var offset = old != null && !enter ? old.scrollOffset : Vector2.zero;
            screen.Clear();
            var front = Look.Paint(new VisualElement(), (p, w, h) => Look.House(p, w, h, Look.RoofHeight));
            front.style.width = width; front.style.maxWidth = Length.Percent(94); front.style.maxHeight = Length.Percent(96); front.style.flexShrink = 1;
            front.style.paddingTop = Look.RoofHeight + 22; front.style.paddingBottom = 34; front.style.paddingLeft = front.style.paddingRight = 60;
            if (title != "")
            {
                var over = Across(front); over.style.top = 20;
                var sign = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Board(p, w, h, Art.Col("oakDark"), 2)); Pad(sign, 5, 38); over.Add(sign);
                Text(sign, 38, true).text = title;
            }
            var body = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; body.style.flexShrink = 1; Pad(body.contentContainer, 2, 12); body.contentContainer.style.paddingBottom = 8; front.Add(body); screen.Add(front);
            if (offset != Vector2.zero) body.schedule.Execute(() => body.scrollOffset = offset);
            front.AddToClassList("house");
            if (enter) { front.AddToClassList("house--away"); front.schedule.Execute(() => front.RemoveFromClassList("house--away")); }
            return (body, front);
        }

        static Plank Btn(VisualElement parent, string text, System.Action click, bool enabled = true)
        {
            var b = new Plank(text, () => { Sfx.Play("wood", 0.5f); click(); }).Enable(enabled);
            b.style.height = 58; b.style.marginTop = 12; parent.Add(b);
            return b;
        }
        /// <summary>A plank of the main list, which moves a little when the mouse is on it.</summary>
        static Plank Entry(VisualElement parent, string text, System.Action click, bool strong = false) { var b = Btn(parent, text, click); b.Strong = strong; b.AddToClassList("entry"); return b; }
        /// <summary>A small plank inside a row.</summary>
        static Plank Key(VisualElement parent, string text, float width, System.Action click, bool enabled = true)
        {
            var b = Btn(parent, text, click, enabled); b.style.marginTop = 0; b.style.height = 48; b.style.width = width; b.style.justifyContent = Justify.Center; b.style.paddingLeft = b.style.paddingRight = 6; b.label.style.fontSize = 24;
            return b;
        }
        static VisualElement Row(VisualElement parent, float top)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore }; r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center; r.style.marginTop = top; r.style.flexShrink = 0; parent.Add(r);
            return r;
        }
        /// <summary>A row on its own clay slab: picture, name and a line about it. What is added later stands on the right.</summary>
        static VisualElement Slab(VisualElement parent, string icon, string name, string text, out VisualElement head)
        {
            var r = Look.Paint(Row(parent, 9), (p, w, h) => Look.Facets(p, 0, 0, w, h, Look.Slab, 90)); Pad(r, 9, 16); r.style.minHeight = 72;
            if (icon != null) Look.Icon(r, icon, 44);
            var words = new VisualElement { pickingMode = PickingMode.Ignore }; words.style.flexGrow = words.style.flexShrink = 1; words.style.flexBasis = 0; r.Add(words);
            head = Row(words, 0); Text(head, 25, true).text = name;
            if (text != "") Small(words, text);
            return r;
        }
        /// <summary>A setting: its name on the left, what is added later on the right.</summary>
        static VisualElement Setting(VisualElement parent, string text)
        {
            var r = Row(parent, 0); r.style.minHeight = 58; var l = Text(r, 24); l.text = text; l.style.flexGrow = l.style.flexShrink = 1; l.style.flexBasis = 0;
            return r;
        }
        static VisualElement ModelOf(VisualElement parent, Village v, float width, float height)
        {
            var e = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Model(p, w, h, v)); e.style.width = width; e.style.height = height; e.style.flexShrink = 0; parent.Add(e);
            return e;
        }
        static StakeBar Built(VisualElement parent, Village v, float height) { var b = new StakeBar(height); b.Set(v.Progress); parent.Add(b); return b; }
        static string EpochOf(Village v) => T(Plans.EpochNames[Mathf.Min(v.Epoch, Plans.EpochNames.Length - 1)]);

        // ---------- Menü ----------
        /// <summary>Opens a menu page.</summary>
        public void Show(Page p, int settingsTab = 0)
        {
            if (p == Page.Friends) Steam.Begin(true);
            page = p; tab = settingsTab; binding = clearing = -1;
            if (p == Page.Title) { Title = true; game.player.ShowHands(false); }
            enter = true; BuildMenu(); enter = false;
            village.style.display = build.style.display = map.style.display = DisplayStyle.None; menu.style.display = DisplayStyle.Flex; game.builder.Stop();
            play.style.display = DisplayStyle.None;
            Time.timeScale = Title || Friends.Live ? 1 : 0;
            SetCursor();
        }

        void BuildMenu()
        {
            bool title = page == Page.Title;
            menu.style.alignItems = title ? Align.FlexStart : Align.Center;
            menu.style.paddingLeft = title ? 90 : 0;
            menu.style.backgroundColor = Dark(title ? 0 : 0.6f);
            if (title) TitlePage(); else if (page == Page.Pause) PausePage(); else if (page == Page.Help) HelpPage(); else if (page == Page.Saves) SavesPage(); else if (page == Page.Friends) FriendsPage(); else if (page == Page.Credits) CreditsPage(); else SettingsPage();
        }

        void TitlePage()
        {
            var (c, front) = House(menu, 560, "");
            var logo = new VisualElement { pickingMode = PickingMode.Ignore }; logo.style.flexShrink = 0; bool large = Options.I.uiScale > 2; logo.style.marginBottom = large ? 8 : 28; menu.Insert(0, logo);
            var small = Text(logo, large ? 36 : 48, true); small.text = T("a village by hand"); small.style.marginLeft = 12; if (large) small.style.display = DisplayStyle.None;
            var big = Text(logo, large ? 96 : 140, true); big.text = "Thatchfolk"; big.style.marginTop = large ? -14 : -34; big.style.marginBottom = -18;
            foreach (var l in new[] { small, big }) l.style.textShadow = new TextShadow { color = Look.Fade(Look.Ink, 0.85f), offset = new Vector2(0, 4), blurRadius = 3 };
            Entry(c, hasSave ? T("Continue") : T("Start game"), Close, true);
            if (hasSave) Entry(c, T("New village"), () => { int free = Game.FreeSlot(); if (free < 0) Show(Page.Saves); else game.Play(free); });
            Entry(c, T("Play together"), () => Show(Page.Friends));
            Entry(c, T("Saved villages"), () => Show(Page.Saves));
            Entry(c, T("Settings"), () => Show(Page.Settings));
            Entry(c, T("How to play"), () => Show(Page.Help));
            Entry(c, T("Quit"), Application.Quit);
            if (large) foreach (var b in c.Children()) { b.style.height = 52; b.style.marginTop = 7; }
            var note = Small(front, hasSave ? EpochOf(game.V) + ", " + T("{0} parts set", game.V.Placed) + "\n" + game.SaveNote : T("From a Stone Age camp to a free city.")); note.style.marginTop = 12; note.style.marginLeft = 14; note.style.flexShrink = 0; if (large) note.style.display = DisplayStyle.None;
        }

        void PausePage()
        {
            var (c, _) = House(menu, 1280, T("Paused"));
            var sides = Row(c, 0); var list = new VisualElement(); list.style.flexGrow = 1; list.style.flexBasis = 0; sides.Add(list);
            Entry(list, T("Continue"), Close, true);
            Entry(list, T("Play together"), () => Show(Page.Friends));
            if (!game.V.Guest) Entry(list, T("Save"), () => { game.Save(); BuildMenu(); });
            Entry(list, T("Settings"), () => Show(Page.Settings));
            Entry(list, T("How to play"), () => Show(Page.Help));
            Entry(list, T("Stuck? Back to the fire"), () => { game.player.Teleport(Game.Spawn, 180); Close(); });
            Entry(list, game.V.Guest ? T("Leave the village") : T("Save and return to title"), game.ToTitle);
            Entry(list, game.V.Guest ? T("Quit") : T("Save and quit"), Application.Quit);
            var state = new VisualElement { pickingMode = PickingMode.Ignore }; state.style.width = 540; state.style.flexShrink = 0; state.style.marginLeft = 36; sides.Add(state);
            ModelOf(state, game.V, 540, 370);
            var name = Text(state, 34, true); name.text = EpochOf(game.V); var year = Small(state, T(Plans.EpochYears[Mathf.Min(game.V.Epoch, Plans.EpochYears.Length - 1)])); year.style.marginBottom = 8;
            Built(state, game.V, 26);
            var built = Text(state, 23); built.text = T("{0} parts set, {1} villagers", game.V.Placed, game.V.Population); built.style.marginTop = 8;
            var note = Small(state, game.SaveNote);
            foreach (var l in new[] { name, year, built, note }) l.style.unityTextAlign = TextAnchor.UpperCenter;
        }

        void SavesPage()
        {
            var (c, front) = House(menu, 1120, T("Saved villages"));
            Small(c, Game.FreeSlot() < 0 ? T("All places are taken. Clear one for a new village.") : T("Every village has its own place and saves there by itself.")).style.marginBottom = 4;
            for (int i = 0; i < Game.Slots; i++)
            {
                int slot = i; var v = game.Peek(i);
                var r = Look.Paint(Row(c, 9), (p, w, h) => Look.Facets(p, 0, 0, w, h, v == null ? Look.Fade(Look.Slab, 0.45f) : Look.Slab, 90)); Pad(r, 6, 16); r.style.minHeight = 112;
                if (v != null) ModelOf(r, v, 158, 106).style.marginRight = 20;
                var words = new VisualElement { pickingMode = PickingMode.Ignore }; words.style.flexGrow = 1; words.style.flexShrink = 1; words.style.flexBasis = 0; r.Add(words);
                var name = Text(words, 27, true); name.text = v == null ? T("Empty slot") : EpochOf(v); if (v == null) { name.style.color = Look.Dim; name.style.marginLeft = 178; }
                if (v != null)
                {
                    var b = Built(words, v, 18); b.style.width = 330; b.style.marginTop = b.style.marginBottom = 3;
                    Small(words, T("{0} parts set", v.Placed) + (i == Options.I.slot ? ", " + T("last played") : "") + "\n" + Game.WrittenAt(i)).style.fontSize = 20;
                    var empty = Key(r, clearing == i ? T("Really clear?") : T("Clear"), clearing == i ? 220 : 130, () =>
                    {
                        if (clearing != slot) { clearing = slot; BuildMenu(); return; }
                        game.Clear(slot); clearing = -1;
                        if (slot == Options.I.slot) game.ToTitle(); else BuildMenu();
                    });
                    empty.style.marginRight = 10; if (clearing == i) empty.label.style.color = Art.Col("ember");
                }
                Key(r, v == null ? T("New village") : T("Play"), 170, () => game.Play(slot)).Strong = v != null;
            }
            Small(c, T("A cleared village is not deleted. Its file stays in the save folder and only gets a new name.")).style.marginTop = 12;
            Foot(front);
        }

        /// <summary>Open the own village, visit another one, and who is here.</summary>
        void FriendsPage()
        {
            var (c, front) = House(menu, 1120, T("Play together"));
            VisualElement Buttons(string icon, string name, string text) => Slab(c, icon, name, text, out _);
            if (Friends.Live && !Friends.Knocking)
            {
                Small(c, Friends.Now.Host ? T("Your village is open. Up to four can build together, and it is saved here with you.") : T("You are a guest. Your friend's computer keeps the village; your strength waits for you there.")).style.marginBottom = 4;
                foreach (var one in game.players) Slab(c, "people", one == game.players[0] && one.name == "" ? T("You") : game.NameOf(one), T("Strength {0}", one.hero < game.V.heroes.Count ? game.V.heroes[one.hero].strength : 1), out _);
                if (Friends.Now.Host)
                {
                    if (Steam.Ready && Friends.Now.link is not DirectLink) Btn(c, T("Invite friends on Steam"), Steam.Invite).Strong = true;
                    else Small(c, T("Address for your friends at home: {0}", Address())).style.marginTop = 12;
                }
                Btn(c, Friends.Now.Host ? T("Close the village for friends") : T("Leave the village"), () => { bool host = Friends.Now.Host; Friends.Leave(); if (host) BuildMenu(); });
            }
            else
            {
                if (Friends.Note != "") { var note = Text(c, 24, true); note.text = Friends.Note; note.style.color = Art.Col("ember"); note.style.marginBottom = 6; }
                var own = Buttons("house", T("Open my village"), game.V.Placed == 0 ? T("Friends come into the village you play now, a new one.") : T("Friends come into the village you play now: {0}, {1} parts.", EpochOf(game.V), game.V.Placed));
                void Open(bool steam) { Friends.Open(steam); if (Friends.Live && Title) Close(); else BuildMenu(); if (steam && Friends.Live) Steam.Invite(); }
                Key(own, T("Through Steam"), 210, () => Open(true), Steam.Ready).Strong = Steam.Ready; Key(own, T("By address"), 190, () => Open(false)).style.marginLeft = 10;
                Slab(c, "people", T("Visit a friend on Steam"), Steam.Ready ? T("Accept the invitation in Steam, or choose \"Join game\" in your friends list.") : T("Steam is not running. Start it, then start the game again."), out _);
                var visit = Buttons("tree", T("Visit a friend by address"), T("At home in the same network, without Steam."));
                var field = new TextField { value = Options.I.address, maxLength = 60 }; field.style.width = 260; field.style.height = 48; field.style.fontSize = 24; field.AddToClassList("name"); visit.Add(field); field.RegisterValueChangedCallback(e => Options.I.address = e.newValue.Trim());
                Key(visit, Friends.Knocking ? T("Cancel") : T("Visit"), 150, () => { if (Friends.Knocking) Friends.Leave(); else if (Options.I.address != "") Friends.Visit(Options.I.address); BuildMenu(); }).style.marginLeft = 10;
            }
            Foot(front);
        }

        static string Address()
        {
            foreach (var a in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName())) if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a)) return a.ToString();
            return "127.0.0.1";
        }

        /// <summary>Somebody has come or gone: the page about friends is written anew.</summary>
        public void Refresh() { if (Paused && page == Page.Friends) BuildMenu(); }

        /// <summary>The row under a window that does not scroll away. Its first plank leads back.</summary>
        VisualElement Foot(VisualElement front)
        {
            var r = Row(front, 14); r.style.marginLeft = r.style.marginRight = 12; var b = Btn(r, T("Back"), Back); b.style.marginTop = 0; b.style.width = 220;
            return r;
        }

        void HelpPage()
        {
            string K(Act a) => Options.KeyName(a);
            var (c, front) = House(menu, 1120, T("How to play"));
            foreach (var (icon, name, text) in new[]
            {
                ("tree", T("Gather"), T("Fell trees, cut reed and rods, from the first farmers on also dig clay and gather stone: hold [{0}].", K(Act.Use))),
                ("house", T("Build"), T("Press {0}, choose a building and look for a place. Then carry the material to the glowing plan and set it there.", K(Act.Build))),
                ("slots", T("Work it"), T("From the first farmers on, workplaces turn raw goods into posts, daub and thatch. Put material down and lend a hand: hold [{0}].", K(Act.Help))),
                ("people", T("Villagers"), T("Villagers move into finished houses. Give them tasks and buy upgrades: {0}.", K(Act.Village))),
                ("bread", T("Bread"), T("Wheat ripens on finished fields. Farmers reap it and bring the grain to an oven. Whoever has eaten works faster.")),
                ("songs", T("Wishes"), T("Villagers come to you and tell you what they wish for. Look at them and hold [{0}]. Happy people work faster.", K(Act.Use))),
                ("fire", T("Warm up"), T("When you get cold, warm up by the fire or inside a finished house."))
            }) Slab(c, icon, name, text, out _);
            var keys = Row(c, 16); keys.style.flexWrap = Wrap.Wrap; keys.style.justifyContent = Justify.SpaceBetween;
            foreach (var (what, caps) in new[] { (T("Walk"), new[] { K(Act.Forward), K(Act.Left), K(Act.Back), K(Act.Right) }), (T("Jump"), new[] { K(Act.Jump) }), (T("Drop the load"), new[] { K(Act.Drop) }), (T("Map"), new[] { K(Act.Map) }), (T("Menu"), new[] { "Esc" }) })
            {
                var one = Row(keys, 4); Small(one, what).style.marginRight = 10;
                foreach (string cap in caps) Cap(one, cap, 22);
            }
            var credits = Btn(Foot(front), T("Credits"), () => Show(Page.Credits)); credits.style.marginTop = 0; credits.style.marginLeft = 12; credits.style.width = 220;
        }

        /// <summary>Who made what, and the licences that have to travel with the game.</summary>
        void CreditsPage()
        {
            var (c, front) = House(menu, 1120, T("Credits"));
            Text(c, 30, true).text = "Thatchfolk " + Application.version;
            Small(c, T("A game by {0}. Models, sound recipes, texts and code were made with the help of Claude, an AI by Anthropic.", Application.companyName));
            Small(c, T("Sounds mixed with earshot. Made with Unity.")).style.marginBottom = 10;
            foreach (var (what, file) in new[] { (T("Headings: Skranji"), "Skranji"), (T("Text: Alegreya Sans"), "AlegreyaSans"), (T("Playing together: Facepunch.Steamworks"), "Steam") })
            {
                var head = Text(c, 25, true); head.text = what; head.style.marginTop = 14;
                Small(c, Resources.Load<TextAsset>("Licences/" + file).text).style.fontSize = 17;
            }
            Foot(front);
        }

        void SettingsPage()
        {
            var o = Options.I;
            var (c, front) = House(menu, 1120, T("Settings"));
            var tabs = Row(front, 0); tabs.PlaceBehind(c); tabs.style.marginLeft = tabs.style.marginRight = 12; tabs.style.marginBottom = 12;
            string[] names = { T("Graphics"), T("Sound"), T("Controls") };
            for (int i = 0; i < names.Length; i++)
            {
                int k = i; var b = Btn(tabs, names[i], () => { tab = k; binding = -1; BuildMenu(); });
                b.style.marginTop = 0; b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.justifyContent = Justify.Center; if (i > 0) b.style.marginLeft = 10; b.Strong = i == tab;
            }
            c.style.minHeight = 420; c.style.flexShrink = 1;
            if (tab == 0)
            {
                var sizes = new List<Vector2Int> { Vector2Int.zero };
                foreach (var r in UnityEngine.Screen.resolutions) { var s = new Vector2Int(r.width, r.height); if (!sizes.Contains(s)) sizes.Add(s); }
                var own = new Vector2Int(o.width, o.height); if (!sizes.Contains(own)) sizes.Add(own);
                Choice(c, T("Language"), Lang.Names, o.language, i => { o.language = i; Options.Apply(); Relabel(); BuildMenu(); });
                var called = new TextField { value = o.name, maxLength = 18 }; called.textEdition.placeholder = T("Your name"); called.style.width = ChoiceWidth; called.style.height = 48; called.style.fontSize = 24; called.AddToClassList("name"); Setting(c, T("Your name in the village")).Add(called);
                called.RegisterValueChangedCallback(e => o.name = e.newValue.Trim());
                Choice(c, T("Your figure for friends"), System.Array.ConvertAll(Options.Looks, T), o.look, i => o.look = i, true);
                Choice(c, T("Display"), new[] { T("Fullscreen"), T("Window") }, o.window ? 1 : 0, i => { o.window = i == 1; Options.ApplyScreen(); });
                Choice(c, T("Resolution"), sizes.ConvertAll(s => s.x == 0 ? T("Automatic") : s.x + " × " + s.y).ToArray(), sizes.IndexOf(own), i => { o.width = sizes[i].x; o.height = sizes[i].y; Options.ApplyScreen(); }, true);
                Choice(c, T("Quality"), System.Array.ConvertAll(Options.Qualities, T), o.quality, i => { o.quality = i; Options.Apply(); });
                Switch(c, T("Volumetric clouds"), o.clouds, v => { o.clouds = v; Options.Apply(); });
                Switch(c, T("Global illumination"), o.bounce, v => { o.bounce = v; Options.Apply(); });
                Switch(c, T("Film look"), o.film, v => { o.film = v; Options.Apply(); });
                Switch(c, T("VSync (no tearing)"), o.vsync, v => { o.vsync = v; Options.Apply(); BuildMenu(); });
                Choice(c, T("Frame rate limit"), o.vsync ? new[] { T("same as display") } : System.Array.ConvertAll(Options.FpsNames, T), o.vsync ? 0 : o.fps, i => { if (!o.vsync) { o.fps = i; Options.Apply(); } }, true);
                Slider(c, T("Field of view"), 60, 100, o.fov, v => { o.fov = v; Options.Apply(); }, v => Mathf.RoundToInt(v) + "°");
                Choice(c, T("Interface size"), Options.ScaleNames, o.uiScale, i => { o.uiScale = i; Scale(); });
            }
            else if (tab == 1)
            {
                Slider(c, T("Master volume"), 0, 1, o.master, v => { o.master = v; Options.Apply(); }, Percent);
                Slider(c, T("Music"), 0, 1, o.music, v => o.music = v, Percent);
                Slider(c, T("Work and villagers"), 0, 1, o.effects, v => o.effects = v, Percent);
                Slider(c, T("Nature and fire"), 0, 1, o.ambience, v => o.ambience = v, Percent);
            }
            else
            {
                Slider(c, T("Mouse sensitivity"), 0.2f, 3, o.sensitivity, v => o.sensitivity = v, v => Number(v, "0.0"));
                Switch(c, T("Invert mouse up and down"), o.invertY, v => o.invertY = v);
                Switch(c, T("Head bob while walking"), o.headBob, v => o.headBob = v);
                var hint = Small(c, T("Click a key to change it. If the new one is taken, the two swap.")); hint.style.marginTop = 10; hint.style.marginBottom = 4;
                for (int i = 0; i < Options.ActNames.Length; i++)
                {
                    int act = i;
                    var b = Key(Setting(c, T(Options.ActNames[i])), binding == i ? T("Press a key …") : Options.KeyName((Act)i), 270, () => { binding = act; bindFrame = Time.frameCount; BuildMenu(); });
                    b.focusable = false;   // sonst löst Leertaste den Knopf gleich wieder aus
                    b.Strong = binding == i;
                }
            }
            var foot = Foot(front); var gap = new VisualElement(); gap.style.flexGrow = 1; foot.Add(gap);
            Btn(foot, T("Reset all"), () => { Options.Reset(); Scale(); Relabel(); BuildMenu(); }).style.marginTop = 0;
        }

        static string Percent(float v) => Mathf.RoundToInt(v * 100) + " %";
        /// <summary>Writes the lines that stay on the display in the chosen language.</summary>
        public void Relabel() { nextTitle.text = T("Up next"); chill.text = T("Cold"); tasksShown = loadShown = keysShown = null; }
        /// <summary>Applies the size chosen in the settings.</summary>
        public void Scale() => GetComponent<UIDocument>().panelSettings.referenceResolution = Options.I.UiSize;

        const float ChoiceWidth = 500;
        /// <summary>A few values side by side, or many (<paramref name="steps"/>) to step through with two planks.</summary>
        static void Choice(VisualElement parent, string label, string[] names, int index, System.Action<int> set, bool steps = false)
        {
            var row = Setting(parent, label);
            if (steps)
            {
                Label value = null;
                void Step(int d) { index = (index + d + names.Length) % names.Length; value.text = names[index]; set(index); }
                Key(row, "<", 52, () => Step(-1), names.Length > 1);
                value = Text(row, 25, true); value.text = names[index]; value.style.width = ChoiceWidth - 104; value.style.unityTextAlign = TextAnchor.MiddleCenter;
                Key(row, ">", 52, () => Step(1), names.Length > 1);
                return;
            }
            var all = new Plank[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int k = i; all[i] = Key(row, names[i], (ChoiceWidth - 8 * (names.Length - 1)) / names.Length, () => { for (int j = 0; j < all.Length; j++) all[j].Strong = j == k; if (k != index) set(index = k); });
                all[i].Strong = i == index; if (i > 0) all[i].style.marginLeft = 8;
            }
        }
        static void Switch(VisualElement parent, string label, bool on, System.Action<bool> set) => Choice(parent, label, new[] { T("Off"), T("On") }, on ? 1 : 0, i => set(i == 1));

        static void Slider(VisualElement parent, string label, float min, float max, float value, System.Action<float> changed, System.Func<float, string> show)
        {
            var row = Setting(parent, label);
            var s = new Slider(min, max) { value = value }; s.style.width = ChoiceWidth - 90; s.style.marginLeft = s.style.marginRight = 0; row.Add(s);
            s.style.height = s[0].style.height = s[0][0].style.height = 34;   // sonst ist die Fläche zum Klicken 0 hoch
            var stakes = Full(new StakeBar(34)) as StakeBar; s.Add(stakes); stakes.SendToBack(); s.AddToClassList("stakes");   // drawn instead of track and knob
            var number = Text(row, 25, true); number.text = show(value); number.style.width = 90; number.style.unityTextAlign = TextAnchor.MiddleRight;
            stakes.Set((value - min) / (max - min));
            s.RegisterValueChangedCallback(e => { changed(e.newValue); number.text = show(e.newValue); stakes.Set((e.newValue - min) / (max - min)); });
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
            menu.style.display = village.style.display = build.style.display = map.style.display = DisplayStyle.None; map.Clear(); play.style.display = DisplayStyle.Flex;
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
            enter = true; BuildVillage(); enter = false;
            village.style.display = DisplayStyle.Flex; play.style.display = DisplayStyle.None;
            SetCursor();
        }

        void BuildVillage()
        {
            var v = game.V;
            var (c, _) = House(village, 1500, T("Your village"));
            var top = Row(c, 0); top.style.marginBottom = 12;
            foreach (var (icon, n, what) in new[] { ("shell", v.Shells, T("Shells")), ("people", v.Population, T("Villagers")), ("basket", v.Capacity, T("Parts to carry")), ("hands", v.Strength, T("Strength")) })
            {
                Look.Icon(top, icon, 48); var words = new VisualElement { pickingMode = PickingMode.Ignore }; words.style.marginRight = 44; top.Add(words);
                Text(words, 32, true).text = n.ToString(); Small(words, what);
            }
            var gap = new VisualElement(); gap.style.flexGrow = 1; top.Add(gap); Key(top, T("Close"), 200, Close);

            var sides = Row(c, 0); sides.style.alignItems = Align.FlexStart;
            VisualElement Side(float share, string title, string note)
            {
                var side = new VisualElement(); side.style.flexGrow = share; side.style.flexBasis = 0; side.style.flexShrink = 1; sides.Add(side);
                var head = Row(side, 0); var t = Text(head, 30, true); t.text = title; t.style.flexGrow = 1; var l = Text(head, 23); l.text = note; l.style.color = Art.Col("ember");
                return side;
            }
            var left = Side(0.46f, T("Tasks"), v.Idle == 0 ? "" : v.Idle == 1 ? T("1 villager is free") : T("{0} villagers are free", v.Idle)); left.style.marginRight = 36;
            for (int j = 0; j < v.jobs.Length; j++) if (v.Epoch >= Plans.From(Village.JobRaw[j]) || v.jobs[j] > 0)
            {
                int job = j; var row = Slab(left, Jobs[j].icon, T(Jobs[j].name), T(Jobs[j].text), out _);
                Key(row, "−", 48, () => Assign(job, -1), v.jobs[j] > 0);
                var n = Text(row, 30, true); n.text = v.jobs[j].ToString(); n.style.width = 52; n.style.unityTextAlign = TextAnchor.MiddleCenter;
                Key(row, "+", 48, () => Assign(job, 1), v.Idle > 0);
            }
            if (v.Population == 0) Small(left, T("Finish a hut, then the first villagers move in.")).style.marginTop = 10;
            if (v.Population > 0)
            {
                var mood = Row(left, 18); var word = Text(mood, 30, true); word.text = T("Mood"); word.style.marginRight = 18; var merry = new StakeBar(24); merry.style.flexGrow = 1; merry.Set(v.Mood); mood.Add(merry);
                var wishes = v.folk.FindAll(p => p.wish != Wish.None);
                foreach (var p in wishes) Slab(left, IconOf(p), p.Name, Wording(p), out _);
                if (wishes.Count == 0) Small(left, T("Nobody has a wish right now. Happy people work faster.")).style.marginTop = 8;
            }

            var right = Side(0.54f, T("Upgrades"), "");
            for (int i = 0; i < v.B.upgrades.Length; i++)
            {
                int up = i, level = v.upgrades[i]; var u = v.B.upgrades[i];
                var row = Slab(right, u.id, T(u.name), T(u.text), out var head);
                var marks = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) =>
                {
                    for (int k = 0; k < u.max; k++)
                    {
                        float x = k * 14; p.fillColor = k < level ? Art.Col("ember") : Look.Ink; p.BeginPath();
                        p.MoveTo(new Vector2(x + 4, 0)); p.LineTo(new Vector2(x + 13, 0)); p.LineTo(new Vector2(x + 9, h)); p.LineTo(new Vector2(x, h)); p.ClosePath(); p.Fill();
                    }
                });
                marks.style.width = u.max * 14; marks.style.height = 18; marks.style.marginLeft = 14; head.Add(marks);
                if (level >= u.max || v.Placed < u.unlock)
                {
                    var l = Small(row, level >= u.max ? T("Complete") : T("from {0} parts", u.unlock)); l.style.width = 144; l.style.unityTextAlign = TextAnchor.MiddleCenter;
                    continue;
                }
                var buy = Key(row, v.Price(i).ToString(), 144, () => { if (game.V.Buy(up)) Sfx.Play("buy"); BuildVillage(); }, v.CanBuy(i));
                buy.Strong = true; Look.Icon(buy, "price", 28).PlaceBehind(buy.label);
            }
        }

        void Assign(int job, int delta) { game.V.Assign(job, delta); BuildVillage(); }

        // ---------- laufende Anzeige ----------
        /// <summary>Shows or hides everything over the running game, used by the picture run.</summary>
        public void ShowPlay(bool on, bool talk = false) { play.style.display = on || talk ? DisplayStyle.Flex : DisplayStyle.None; foreach (var c in play.Children()) c.visible = on || c == bubbles; mute = !on; }
        bool mute;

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
            epoch.text = T(Plans.EpochNames[e]); years.text = T(Plans.EpochYears[e]);
            count.text = T("{0} parts set", v.Placed); bar.Set(v.Progress);
            shells.text = v.Shells.ToString(); people.text = (v.Population == 1 ? T("1 villager") : T("{0} villagers", v.Population)) + (v.Idle > 0 ? "\n" + T("{0} free", v.Idle) + " [" + Options.KeyName(Act.Village) + "]" : "") + (v.Bread > 0 || v.Farms ? "\n" + (v.Bread == 1 ? T("1 loaf") : T("{0} loaves", v.Bread)) : "");
            if (Time.frameCount % 10 == 0) ShowTasks(v);
            ShowLoad(v);
            coldBox.style.visibility = game.player.cold > 0.3f ? Visibility.Visible : Visibility.Hidden;
            cold.Set(game.player.cold);
            ShowKeys();
            string words = Open ? "" : game.player.prompt ?? (game.player.cold > 0.75f ? T("You are very cold. Go to the fire or into a finished house.") : "");
            if (words != promptShown) { promptShown = words; prompt.Clear(); foreach (string line in words.Split('\n')) Hint(prompt, line, 24).style.justifyContent = Justify.Center; }
            prompt.style.visibility = mute || words == "" ? Visibility.Hidden : Visibility.Visible;
            cross.style.visibility = Open || mute ? Visibility.Hidden : Visibility.Visible;
            toastTime -= Time.unscaledDeltaTime; bannerTime -= Time.unscaledDeltaTime;
            toast.parent.style.opacity = Mathf.Clamp01(toastTime); banner.style.opacity = Open ? 0 : Mathf.Clamp01(bannerTime);
        }

        /// <summary>The keys that always do something, in the corner. What a thing before the eyes needs stands in the middle.</summary>
        void ShowKeys()
        {
            string walk = string.Join("", System.Array.ConvertAll(new[] { Act.Forward, Act.Left, Act.Back, Act.Right }, a => "[" + Options.KeyName(a) + "]"));
            var lines = new List<string> { walk + " " + T("Walk") };
            foreach (var (act, what) in new[] { (Act.Jump, game.player.Sitting ? T("Stand up") : T("Jump")), (Act.Build, T("Choose a building")), (Act.Village, T("Manage the village")), (Act.Map, T("Map")), (Act.Wave, T("Wave")), (Act.Throw, T("Throw a stick")) }) lines.Add(Options.Hint(act, what));
            lines.Add("[Esc] " + T("Menu"));
            string now = string.Join("\n", lines); if (now == keysShown) return;
            keysShown = now; keys.Clear(); foreach (string line in lines) Hint(keys, line, 15);
        }

        /// <summary>A row of words in which everything in square brackets is a key.</summary>
        static VisualElement Hint(VisualElement parent, string line, float size)
        {
            var row = Row(parent, 2); row.style.marginBottom = 2; row.style.flexWrap = Wrap.Wrap; int at = 0;
            void Words(string text) { text = text.Trim(); if (text.Length > 1 && text.EndsWith("·")) { Words(text.TrimEnd('·')); text = "·"; } if (text == "") return; var l = Text(row, size); l.text = text; l.style.marginRight = 8; l.style.flexShrink = 1; }
            foreach (Match m in Regex.Matches(line, @"\[(.[^\]]*)\]")) { Words(line.Substring(at, m.Index - at)); Cap(row, m.Groups[1].Value, size); at = m.Index + m.Length; }   // the bracket itself can be a key too
            Words(line.Substring(at));
            return row;
        }

        /// <summary>A key as a small stone, a mouse button as a small mouse.</summary>
        static void Cap(VisualElement parent, string key, float size)
        {
            string mouse = key == T("Left mouse button") ? "mouseL" : key == T("Right mouse button") ? "mouseR" : key == T("Middle mouse button") || key == T("Mouse wheel") ? "mouseM" : null;
            if (mouse != null) { Look.Icon(parent, mouse, size * 1.5f).style.marginRight = 5; return; }
            var stone = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Board(p, w, h, Art.Col("stoneDark"), 1)); Pad(stone, size * 0.18f, size * 0.5f); stone.style.minWidth = size * 1.8f; stone.style.alignItems = Align.Center; stone.style.marginRight = 5; parent.Add(stone);
            Text(stone, size, true).text = key;
        }

        /// <summary>What the player carries, one picture for each good.</summary>
        void ShowLoad(Village v)
        {
            string drop = Options.Hint(Act.Drop, T("Drop the load")), now = string.Join(",", v.carry) + "/" + v.Capacity + drop;
            if (now == loadShown) return;
            loadShown = now; load.Clear();
            for (int i = 0; i < v.carry.Length; i++)
            {
                if (v.carry[i] == 0) continue;
                Look.Icon(load, (Item)i, 32); var l = Text(load, 23); l.text = Names.Of((Item)i) + " × " + v.carry[i]; l.style.marginRight = 22;
            }
            if (v.Carried == 0) { var l = Text(load, 23); l.text = T("Empty hands"); l.style.marginRight = 22; }
            var room = Text(load, 23, true); room.text = v.Carried + " / " + v.Capacity; room.style.color = v.Room > 0 ? Look.Dim : Art.Col("ember");
            if (v.Carried > 0) Hint(load, drop, 21).style.marginLeft = 26;
        }

        /// <summary>What the epoch asks for, and the building sites close by with the good they need next.</summary>
        void ShowTasks(Village v)
        {
            var at = game.player.transform.position; var near = v.sites.FindAll(s => !s.Complete); near.Sort((a, b) => (a.plan.pos - at).sqrMagnitude.CompareTo((b.plan.pos - at).sqrMagnitude)); if (near.Count > 4) near.RemoveRange(4, near.Count - 4);
            string now = v.Placed + "/" + v.sites.Count + "/" + v.Epoch + string.Join(",", near.ConvertAll(s => s.id)) + Options.KeyName(Act.Use) + Options.KeyName(Act.Build);
            if (now == tasksShown) return;
            tasksShown = now; tasks.Clear();
            if (v.sites.Count == 0) Text(tasks, 22).text = T("Press [{0}], choose the hut and look for a nice place.", Options.KeyName(Act.Build));
            else if (v.Placed < 4) Text(tasks, 22).text = T("Fell a birch (hold [{0}]) and carry the logs to the glowing plan.", Options.KeyName(Act.Use));
            if (v.Won) Text(tasks, 22).text = T("Every goal is reached. Build as you like with [{0}].", Options.KeyName(Act.Build));
            else foreach (var g in Plans.Goals[v.Epoch])
            {
                int n = Mathf.Min(g.count, v.Count(g.id)); bool open = n < g.count; var row = Row(tasks, 5);
                var name = Text(row, 22); name.text = T(Plans.Find(g.id).name); name.style.flexGrow = name.style.flexShrink = 1; name.style.flexBasis = 0; if (!open) name.style.color = Look.Dim;
                var done = Text(row, 21, true); done.text = open ? n + " / " + g.count : T("done"); done.style.color = open ? Art.Col("ember") : Look.Dim;
            }
            if (near.Count > 0) { var line = Small(tasks, T("Building sites")); line.style.marginTop = 10; line.style.fontSize = 20; }
            foreach (var s in near)
            {
                int phase = s.Phase, open = 0; Item item = 0;
                for (int i = 0; i < s.done.Length; i++) if (s.IsOpen(i)) { open++; item = s.plan.slots[i].item; }
                var row = Row(tasks, 7); Look.Icon(row, item, 38);
                var words = new VisualElement { pickingMode = PickingMode.Ignore }; words.style.flexGrow = words.style.flexShrink = 1; words.style.flexBasis = 0; row.Add(words);
                Text(words, 23).text = T(s.plan.name); Small(words, T("{0}: {1} to go", Names.Of(item), open * v.B.partCost)).style.fontSize = 20;
                var done = Text(row, 21, true); done.text = s.DoneCount * 100 / s.done.Length + " %"; done.style.color = Art.Col("ember");
            }
        }

        // ---------- map ----------
        /// <summary>Opens the map of the valley, or closes it.</summary>
        public void ToggleMap()
        {
            if (Paused) return;
            if (Open) { Close(); return; }
            game.builder.Stop(); enter = true; BuildMap(); enter = false;
            map.style.display = DisplayStyle.Flex; play.style.display = DisplayStyle.None;
            SetCursor();
        }

        void BuildMap()
        {
            const float side = 330; var ui = root.layout.size; if (float.IsNaN(ui.x) || ui.x < 1) ui = Options.I.UiSize;
            float width = Mathf.Min((ui.y * 0.96f - Look.RoofHeight - 72) * Chart.Shape, ui.x * 0.94f - side - 180);   // as large as the window under the roof
            var (c, _) = House(map, width + side + 180, T("The valley")); var sides = Row(c, 0); sides.style.alignItems = Align.Stretch;
            var chart = new Chart(game, width); sides.Add(chart);
            var right = new VisualElement(); right.style.width = side; right.style.marginLeft = 34; right.style.flexShrink = 0; sides.Add(right);
            void Line(VisualElement picture, string text) { var r = Row(right, 7); if (picture != null) r.Add(picture); var l = Text(r, 23); l.text = text; l.style.flexShrink = 1; }
            VisualElement Sketch(System.Action<Painter2D, float, float> draw) { var e = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, draw); e.style.width = e.style.height = 30; e.style.marginRight = 12; e.style.flexShrink = 0; return e; }
            void Sign(string icon, string text) { var r = Row(right, 7); Look.Icon(r, icon, 30).style.marginRight = 12; Text(r, 23).text = text; }
            for (int i = 0; i < game.players.Count; i++) { var one = game.players[i]; Line(Sketch((p, w, h) => Chart.Arrow(p, new Vector2(w / 2, h / 2 + 2), 0, Art.Col(Friends.Colours[one.hero % 4]), 11)), i == 0 ? T("You") : game.NameOf(one)); }
            if (game.V.Population > 0) Line(Sketch((p, w, h) => { p.fillColor = Look.Linen; p.BeginPath(); p.Arc(new Vector2(w / 2, h / 2), 5, 0, 360); p.ClosePath(); p.Fill(); }), T("Villagers"));
            if (game.V.folk.Exists(o => o.wish != Wish.None)) Line(Sketch((p, w, h) => { p.fillColor = Art.Col("ember"); p.BeginPath(); p.Arc(new Vector2(w / 2, h / 2), 5, 0, 360); p.ClosePath(); p.Fill(); }), T("Has a wish"));
            if (game.V.sites.Exists(s => !s.Complete)) Line(Sketch((p, w, h) => { p.strokeColor = Art.Col("ember"); p.lineWidth = 3; p.BeginPath(); p.MoveTo(new Vector2(4, 7)); p.LineTo(new Vector2(w - 4, 7)); p.LineTo(new Vector2(w - 4, h - 7)); p.LineTo(new Vector2(4, h - 7)); p.ClosePath(); p.Stroke(); }), T("Building sites"));
            Sign("fire", T("Fire")); foreach (var item in chart.found) Sign(Look.Goods[(int)item], Names.Of(item)); Sign("tree", T("Forest, wood"));
            foreach (var p in game.V.folk) if (p.wish == Wish.Walk) { var l = Text(right, 23); l.style.marginTop = 12; l.style.color = Art.Col("ember"); l.text = T("{0} wants to go here: {1}", p.Name, T(Folk.Places[p.thing].name)); }
            var gap = new VisualElement(); gap.style.flexGrow = 1; right.Add(gap); Btn(right, T("Close"), Close);
        }

        // ---------- choosing a building ----------
        int group;
        /// <summary>Which kind of buildings the catalogue shows.</summary>
        public int Group { set { group = value; BuildCatalog(); } }
        /// <summary>Opens the catalogue of buildings, or closes it.</summary>
        public void ToggleBuild()
        {
            if (Paused) return;
            if (game.builder.Busy) game.builder.Stop();
            if (Open) { Close(); return; }
            enter = true; BuildCatalog(); enter = false;
            build.style.display = DisplayStyle.Flex; play.style.display = DisplayStyle.None;
            SetCursor();
        }

        void BuildCatalog()
        {
            var v = game.V; var (c, front) = House(build, 1420, T("What shall we build?"));
            var groups = new List<string>(); foreach (var p in Plans.Catalog) if (p.group != null && !groups.Contains(p.group)) groups.Add(p.group);
            var tabs = Row(front, 0); tabs.PlaceBehind(c); tabs.style.marginLeft = tabs.style.marginRight = 12; tabs.style.marginBottom = 12;
            for (int i = 0; i < groups.Count; i++)
            {
                int k = i; var b = Btn(tabs, T(groups[i]), () => { group = k; BuildCatalog(); });
                b.style.marginTop = 0; b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.justifyContent = Justify.Center; b.style.paddingLeft = b.style.paddingRight = 6; b.label.style.fontSize = 24; if (i > 0) b.style.marginLeft = 10; b.Strong = i == group;
            }
            var cards = new VisualElement(); cards.style.flexDirection = FlexDirection.Row; cards.style.flexWrap = Wrap.Wrap; cards.style.flexShrink = 0;
            var room = new VisualElement(); room.style.minHeight = 580; room.style.flexShrink = 0; room.Add(cards); c.Add(room);   // not on the cards themselves, or every row gets as high
            foreach (var p in System.Linq.Enumerable.OrderBy(Plans.Catalog, x => x.epoch))   // the catalogue itself is in the order of the saves
            {
                if (p.group != groups[group]) continue;
                bool open = p.epoch <= v.Epoch; var goal = v.Won ? default : System.Array.Find(Plans.Goals[v.Epoch], g => g.id == p.id);
                var card = Look.Paint(new VisualElement(), (q, w, h) => Look.Facets(q, 0, 0, w, h, open ? Look.Slab : Look.Fade(Look.Slab, 0.45f), 110)); Pad(card, 7, 14); card.style.width = 296; card.style.marginRight = card.style.marginTop = 12; cards.Add(card);
                var picture = new Image { image = Resources.Load<Texture2D>("Previews/" + p.id), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore }; picture.style.height = 90; picture.style.marginBottom = 4; picture.style.opacity = open ? 1 : 0.35f; card.Add(picture);
                Text(card, 25, true).text = T(p.name);
                var line = Small(card, open ? T(p.text) : T("from “{0}” on", T(Plans.EpochNames[p.epoch]))); line.style.flexGrow = 1; line.style.fontSize = 20;
                var need = Row(card, 6); need.style.flexWrap = Wrap.Wrap; var parts = new int[Village.Goods]; foreach (var s in p.slots) parts[(int)s.item]++;
                for (int i = 0; i < parts.Length; i++) if (parts[i] > 0) { var pair = Row(need, 0); Look.Icon(pair, (Item)i, 24).style.marginRight = 3; var n = Text(pair, 20); n.text = (parts[i] * v.B.partCost).ToString(); n.style.marginRight = 8; }
                var go = Btn(card, goal.id != null && v.Count(p.id) < goal.count ? T("Build ({0} of {1})", v.Count(p.id), goal.count) : T("Build"), () => { Close(); game.builder.Begin(p); }, open);
                go.style.marginTop = 5; go.style.height = 42; go.style.justifyContent = Justify.Center; go.label.style.fontSize = 24; go.Strong = goal.id != null && v.Count(p.id) < goal.count;
            }
            var foot = Row(front, 14); foot.style.marginLeft = foot.style.marginRight = 12; var back = Btn(foot, T("Close"), Close); back.style.marginTop = 0; back.style.width = 220; var gap = new VisualElement(); gap.style.flexGrow = 1; foot.Add(gap);
            Btn(foot, T("Take down a building"), () => { Close(); game.builder.Raze(); }, v.sites.Exists(v.CanRaze)).style.marginTop = 0;
        }

        // ---------- what villagers say ----------
        /// <summary>The wish of a villager in their own words.</summary>
        static string Wording(Person p) => T(Talk.Of(p), p.wish switch
        {
            Wish.Build => T(Plans.Catalog[p.thing].name), Wish.Bring => p.need - p.have + " × " + Names.Of((Item)p.thing), Wish.Work => T(Jobs[p.thing].name), Wish.Walk => T(Folk.Places[p.thing].name), _ => ""
        });
        static string IconOf(Person p) => p.wish switch { Wish.Build => "house", Wish.Bring => Look.Goods[p.thing], Wish.Work => "hands", Wish.Rest => "slots", Wish.Fire => "fire", _ => "shoes" };

        class Bubble { public VisualElement board; public Label text; public VisualElement icon; public string shown = "", pictured = ""; public float open; }
        readonly Dictionary<Villager, Bubble> talking = new Dictionary<Villager, Bubble>(); readonly Dictionary<Villager, (string text, float until)> said = new Dictionary<Villager, (string text, float until)>();

        /// <summary>Lets a villager say something for all to see, as long as it takes to read.</summary>
        public void Say(Villager v, string text) => said[v] = (text, Time.time + 2.5f + text.Length * 0.06f);

        readonly Dictionary<Someone, Label> tags = new Dictionary<Someone, Label>();
        /// <summary>The names of the other players over their heads.</summary>
        void Tags(Camera cam)
        {
            foreach (var one in game.players)
            {
                if (one == game.players[0]) continue;
                if (!tags.TryGetValue(one, out var l)) { tags[one] = l = Text(bubbles, 24, true); l.style.color = Color.Lerp(Art.Col(Friends.Colours[one.hero % 4]), Color.white, 0.45f); l.style.position = Position.Absolute; l.style.textShadow = new TextShadow { color = Look.Ink, offset = new Vector2(0, 2), blurRadius = 2 }; l.style.unityTextOutlineColor = Look.Ink; l.style.unityTextOutlineWidth = 0.6f; }
                var head = one.at + Vector3.up * 2.1f; bool seen = Vector3.Dot(head - cam.transform.position, cam.transform.forward) > 0.5f; l.style.display = seen ? DisplayStyle.Flex : DisplayStyle.None; if (!seen) continue;
                float far = (head - cam.transform.position).magnitude; l.text = game.NameOf(one) + (far > 30 ? " · " + Mathf.RoundToInt(far) + " m" : "");
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, head, cam); float w = l.resolvedStyle.width; l.style.left = at.x - (float.IsNaN(w) ? 0 : w / 2); l.style.top = at.y - 30;
            }
            foreach (var gone in new List<Someone>(tags.Keys)) if (!game.players.Contains(gone)) { tags[gone].RemoveFromHierarchy(); tags.Remove(gone); }
        }

        /// <summary>Speech bubbles over the heads. A wish shows as a small picture from afar and in words close by.</summary>
        void LateUpdate()
        {
            if (game == null || play.resolvedStyle.display == DisplayStyle.None || root.panel == null) return;
            var cam = game.player.cam; var eye = cam.transform.position; Tags(cam);
            float wide = play.layout.width, high = play.layout.height; taken.Clear(); foreach (var sign in signs) taken.Add(sign.layout);
            speakers.Clear(); foreach (var v in game.villagers) if (v != null && v.person != null) speakers[(Head(v) - eye).sqrMagnitude] = v;
            foreach (var v in speakers.Values)
            {
                var head = Head(v); float far = (head - eye).magnitude;
                bool speaks = said.TryGetValue(v, out var words) && words.until > Time.time && far < 22, wishes = v.person.wish != Wish.None && far < 45;
                bool seen = (speaks || wishes) && Vector3.Dot(head - eye, cam.transform.forward) > 0.5f; var at = seen ? RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, head, cam) : default;
                seen &= at.x > 0 && at.x < wide && at.y > 0 && at.y < high;
                talking.TryGetValue(v, out var b);
                if (!seen) { if (b != null) { b.board.style.display = DisplayStyle.None; b.open = 0; } continue; }
                if (b == null)
                {
                    talking[v] = b = new Bubble();
                    b.board = Look.Paint(new VisualElement { pickingMode = PickingMode.Ignore }, (p, w, h) => Look.Balloon(p, w, h)); b.board.style.position = Position.Absolute; b.board.style.maxWidth = 400; b.board.style.flexDirection = FlexDirection.Row; b.board.style.alignItems = Align.Center; Pad(b.board, 10, 16); b.board.style.paddingBottom = 22; bubbles.Add(b.board);
                    b.text = Text(b.board, 22); b.text.style.color = Look.Ink; b.text.style.flexShrink = 1;
                }
                bool full = speaks || far < 9; string text = !full ? "" : speaks ? words.text : Wording(v.person), picture = wishes && !speaks ? IconOf(v.person) : "";
                if (picture != b.pictured) { b.pictured = picture; b.icon?.RemoveFromHierarchy(); b.icon = null; if (picture != "") { b.icon = Look.Icon(b.board, picture, 34); b.icon.SendToBack(); } }
                if (text != b.shown) { b.shown = text; b.text.text = text; b.text.style.display = text == "" ? DisplayStyle.None : DisplayStyle.Flex; b.open = 0; }
                if (b.icon != null) b.icon.style.marginRight = text == "" ? 0 : 12;
                b.board.style.display = DisplayStyle.Flex; float w0 = b.board.resolvedStyle.width, h0 = b.board.resolvedStyle.height; if (float.IsNaN(w0)) w0 = h0 = 0;
                // whole on the screen, and nearer people first: who would talk over them or over a board waits
                var place = new Rect(Mathf.Clamp(at.x - w0 / 2, 8, Mathf.Max(8, wide - w0 - 8)), Mathf.Max(8, at.y - h0), w0, h0); bool room = !taken.Exists(r => r.Overlaps(place)); if (room) taken.Add(place);
                b.open = Mathf.MoveTowards(b.open, room ? 1 : 0, Time.deltaTime * 5);
                b.board.style.left = place.x; b.board.style.top = place.y; b.board.style.opacity = b.open * Mathf.Clamp01((45 - far) / 8); b.board.style.scale = new Scale(Vector3.one * (0.8f + 0.2f * b.open) * Mathf.Clamp(1.15f - far * 0.012f, 0.6f, 1));
            }
        }

        static Vector3 Head(Villager v) => v.transform.position + Vector3.up * (v.Sitting ? 1.75f : 2.25f) * v.Size;
        readonly List<Rect> taken = new List<Rect>(); readonly List<VisualElement> signs = new List<VisualElement>(); readonly SortedList<float, Villager> speakers = new SortedList<float, Villager>();
    }
}
