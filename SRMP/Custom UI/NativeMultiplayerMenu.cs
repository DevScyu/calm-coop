using SRMultiplayer.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SRMultiplayer
{
    /// <summary>
    /// The Multiplayer screen in the game's own main and pause menus. Built from a copy of the
    /// Options screen so it gets the game's panel, fonts, sounds and controller navigation.
    /// </summary>
    public static class NativeMultiplayerMenu
    {
        public const string Label = "Multiplayer";
        public const string InternetPlayWiki = "https://github.com/DevScyu/calm-coop/wiki/Playing-over-the-internet";
        public static readonly Regex UsernamePattern = new Regex(@"^[a-zA-Z_][\w]*$");

        /// <summary>Set when a save is picked from the main menu's Host list; MultiplayerUI hosts once it loads.</summary>
        public static bool HostWhenLoaded;
        public static string PortsInUse => $"Couldn't start hosting. Ports {NetworkServer.BasePort} to {NetworkServer.BasePort + NetworkServer.PortCount - 1} are all in use.";

        public static Button CloneButton(Button template, Transform parent, string label, UnityAction onClick)
        {
            var go = Object.Instantiate(template.gameObject, parent, false);
            go.name = "SRMP_" + label;
            go.SetActive(true);
            foreach (var x in go.GetComponentsInChildren<XlateText>(true)) Object.DestroyImmediate(x);
            foreach (var x in go.GetComponentsInChildren<InitSelected>(true)) Object.DestroyImmediate(x);
            var b = go.GetComponent<Button>();
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(onClick);
            var text = go.GetComponentInChildren<TMP_Text>();
            text.richText = false; // game and player names come from the network
            text.text = label;
            return b;
        }

        /// <summary>Links each active selectable to the one above and below, as the game's OptionsUI.SetupVertNav does.</summary>
        public static void LinkVertically(IList<Selectable> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i > 0 ? items[i - 1] : null;
                nav.selectOnDown = i < items.Count - 1 ? items[i + 1] : null;
                items[i].navigation = nav;
            }
        }

        public static void LinkColumn(Transform column) =>
            LinkVertically(column.GetComponentsInChildren<Selectable>(false).Where(s => s.IsActive()).ToList());

        public static MultiplayerScreen Open(GameObject optionsPrefab, GameObject textFieldSource)
        {
            var go = Object.Instantiate(optionsPrefab);
            go.name = "SRMP_MultiplayerUI";
            // Immediately, so PauseMenu.WaitFor finds our BaseUI and not the one being removed.
            Object.DestroyImmediate(go.GetComponent<OptionsUI>());
            var main = go.transform.Find("MainPanel");
            Object.DestroyImmediate(main.Find("TabsPanel").gameObject);
            var content = main.Find("ContentPanel");
            var other = content.Find("OtherPanel");
            foreach (var child in content.Cast<Transform>().Where(c => c != other).ToList()) Object.DestroyImmediate(child.gameObject);
            other.gameObject.SetActive(true);
            // The tab area is gone: let the content fill the window under the title.
            Stretch(content, MultiplayerScreen.Margin, MultiplayerScreen.TitleSpace);
            Stretch(other, 0, 0);
            Stretch(other.Find("MiscPanel"), 0, 0);

            var close = main.Find("CloseButton").GetComponent<Button>();
            var screen = go.AddComponent<MultiplayerScreen>();
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(screen.Close);
            screen.Init(main.Find("Title").GetComponent<TMP_Text>(), other.Find("MiscPanel"), textFieldSource);
            return screen;
        }

        private static void Stretch(Transform t, float margin, float top)
        {
            var r = (RectTransform)t;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(margin, margin);
            r.offsetMax = new Vector2(-margin, -top);
        }

        public static void ShowError(string text)
        {
            var dialog = SRSingleton<GameContext>.Instance.UITemplates.CreateErrorDialog(MessageUtil.Taint(text));
            var pause = SRSingleton<PauseMenu>.Instance;
            if (pause != null && pause.gameObject.activeInHierarchy && MultiplayerScreen.Current == null) pause.WaitFor(dialog);
        }

        public static void Confirm(string text, Action onConfirm) =>
            SRSingleton<GameContext>.Instance.UITemplates.CreateConfirmDialog(MessageUtil.Taint(text), () => onConfirm());

        public static void HostSave(GameData.Summary save)
        {
            HostWhenLoaded = true;
            SRSingleton<GameContext>.Instance.AutoSaveDirector.BeginLoad(save.name, save.saveName, () =>
            {
                HostWhenLoaded = false;
                ShowError("Couldn't load that save.");
            });
        }

        public static string DefaultUsername() => "Rancher" + UnityEngine.Random.Range(1000, 10000);
    }

    /// <summary>The last few hosts this player joined, so they can join again with one press.</summary>
    public static class RecentHosts
    {
        private const string Key = "SRMP_RecentHosts";
        private const int Max = 5;

        public struct Host { public string Name, Address; }

        public static List<Host> All() =>
            PlayerPrefs.GetString(Key, "").Split('\n').Select(l => l.Split('|')).Where(p => p.Length == 2)
                .Select(p => new Host { Name = p[0], Address = p[1] }).ToList();

        public static void Remember(string name, string address)
        {
            if (string.IsNullOrEmpty(address)) return;
            name = (name ?? address).Replace("|", "").Replace("\n", "");
            // One entry per host: the same game reached at another address replaces the old one.
            var list = All().Where(h => h.Address != address && h.Name != name).Take(Max - 1).ToList();
            list.Insert(0, new Host { Name = name, Address = address });
            PlayerPrefs.SetString(Key, string.Join("\n", list.Select(h => h.Name + "|" + h.Address)));
        }
    }

    public class MultiplayerScreen : BaseUI
    {
        public static MultiplayerScreen Current { get; private set; }

        // Canvas units: space kept for the title, and the margin round the content.
        public const float TitleSpace = 90, Margin = 30;
        private const float MinWidth = 640, ColumnPadding = 24;

        private enum Page { Home, Host, Join, Name }

        private Page m_Page;
        private Transform m_Column, m_Templates;
        private Button m_ButtonTemplate;
        private TMP_Text m_LabelTemplate;
        private GameObject m_FieldTemplate;
        private string m_State;
        private bool m_ShowAddress;
        private string m_NameDraft;
        private bool m_Shift = true;
        private readonly int[] m_Octets = new int[4];
        private InputField m_AddressField;
        private string m_AddressText;

        public void Init(TMP_Text title, Transform column, GameObject textFieldSource)
        {
            Current = this;
            foreach (var x in title.GetComponents<XlateText>()) DestroyImmediate(x);
            title.text = NativeMultiplayerMenu.Label;
            m_Column = column;
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.padding = new RectOffset((int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding);

            // Keep one button, one label and one text field to copy from, then clear the column.
            m_Templates = new GameObject("SRMP_Templates").transform;
            m_Templates.SetParent(transform, false);
            m_Templates.gameObject.SetActive(false);
            m_ButtonTemplate = Instantiate(column.Find("ResetProfileButton").gameObject, m_Templates).GetComponent<Button>();
            m_LabelTemplate = Instantiate(column.Find("TutorialsRow/Text").gameObject, m_Templates).GetComponent<TMP_Text>();
            foreach (var x in m_LabelTemplate.GetComponents<XlateText>()) DestroyImmediate(x);
            m_LabelTemplate.alignment = TextAlignmentOptions.Left;
            m_LabelTemplate.enableWordWrapping = true;
            if (textFieldSource != null)
            {
                m_FieldTemplate = Instantiate(textFieldSource, m_Templates);
                foreach (var x in m_FieldTemplate.GetComponents<InitSelected>()) DestroyImmediate(x);
            }

            var address = PlayerPrefs.GetString("SRMP_IP", "");
            var parts = address.Split('.');
            for (int i = 0; i < 4; i++) m_Octets[i] = parts.Length == 4 && int.TryParse(parts[i], out int v) && v >= 0 && v <= 255 ? v : new[] { 192, 168, 1, 2 }[i];

            if (Levels.isMainMenu()) SRSingleton<NetworkClient>.Instance.SendDiscoverMessage();
            Rebuild();
        }

        public override bool Closeable() => SRSingleton<SceneContext>.Instance == null || base.Closeable();

        public override void OnCancelPressed()
        {
            if (OtherDialogOpen()) return;
            if (m_Page != Page.Home) { Show(Page.Home); return; }
            base.OnCancelPressed();
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            base.OnDestroy();
        }

        private bool OtherDialogOpen() => FindObjectsOfType<BaseUI>().Any(b => b != this && (b is ErrorUI || b is ConfirmUI));

        public override void Update()
        {
            base.Update();
            if (m_Page == Page.Name) TypeFromKeyboard();
            if (StateKey() != m_State) Rebuild();
        }

        /// <summary>Everything the page shows; the page is rebuilt when it changes.</summary>
        private string StateKey()
        {
            var client = SRSingleton<NetworkClient>.Instance;
            var server = NetworkServer.Instance;
            // The Join page's address field must survive while the player types, so LAN results only count on Home.
            bool home = m_Page == Page.Home && Levels.isMainMenu();
            return string.Join("|", m_Page, Globals.IsServer, Globals.IsClient, home ? client.LocalGames.Count : 0, home && client.IsJoining,
                client.LookingForGameAt, string.Join(",", Globals.Players.Values.Select(p => p?.Username)), server.PortMapping, server.PublicAddress,
                m_ShowAddress, NetworkServer.UPnPEnabled, Globals.Username, m_NameDraft, m_Shift);
        }

        /// <summary>Switches page; Update rebuilds next frame, so a button never destroys itself mid-click.</summary>
        private void Show(Page page)
        {
            m_Page = page;
            m_NameDraft = page == Page.Name ? Globals.Username : null;
            m_Shift = string.IsNullOrEmpty(m_NameDraft);
            if (page == Page.Join) m_AddressText = string.Join(".", m_Octets);
        }

        private void Rebuild()
        {
            m_State = StateKey();
            var selected = EventSystem.current?.currentSelectedGameObject;
            string selectedName = selected != null && selected.transform.IsChildOf(m_Column) ? selected.name : null;
            foreach (var child in m_Column.Cast<Transform>().ToList()) DestroyImmediate(child.gameObject);
            m_AddressField = null;

            if (Levels.isMainMenu())
            {
                if (m_Page == Page.Host) HostPage();
                else if (m_Page == Page.Join) JoinPage();
                else if (m_Page == Page.Name) NamePage();
                else HomePage();
            }
            else if (Globals.IsServer) HostingPage();
            else if (Globals.IsClient) GuestPage();
            else if (m_Page == Page.Name) NamePage();
            else NotHostingPage();
            // Both players need the same build; this is where they compare it.
            if (m_Page == Page.Home) Text("calm-coop " + Globals.Version);

            LinkPage();
            var keep = selectedName == null ? null : m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.name == selectedName);
            // As in the game's own screens: with a pad, the input module selects InitSelected.Current when nothing is selected.
            var first = m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.IsActive());
            if (first != null) first.gameObject.AddComponent<InitSelected>();
            if (keep != null) EventSystem.current?.SetSelectedGameObject(keep.gameObject);
            FitWindow();
        }

        /// <summary>Sizes the window to the page, like the game's own small dialogs, instead of the Options screen's size.</summary>
        private void FitWindow()
        {
            var column = (RectTransform)m_Column;
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            var main = (RectTransform)column.parent.parent.parent; // MiscPanel / OtherPanel / ContentPanel / MainPanel
            main.anchorMin = main.anchorMax = new Vector2(0.5f, 0.5f);
            float width = Mathf.Max(MinWidth, LayoutUtility.GetPreferredWidth(column) + 2 * Margin);
            main.sizeDelta = new Vector2(width, TitleSpace + LayoutUtility.GetPreferredHeight(column) + Margin);
        }

        private void HomePage()
        {
            NameRow();
            Button("Host a game", () => Show(Page.Host));
            Button("Join by IP address", () => Show(Page.Join));

            Text("Games on your network");
            var client = SRSingleton<NetworkClient>.Instance;
            if (client.IsJoining)
            {
                Text("Joining...");
                return;
            }
            foreach (var game in client.LocalGames.Take(4))
                Button(game.Name, () => client.JoinLocal(game));
            if (client.LocalGames.Count == 0) Text("No games found on your network.");
            Button("Search again", client.SendDiscoverMessage);

            var recent = RecentHosts.All();
            if (recent.Count > 0) Text("Recent games");
            foreach (var host in recent) Button(host.Name, () => client.Join(host.Address, host.Name));
        }

        private void HostPage()
        {
            var saves = SRSingleton<GameContext>.Instance.AutoSaveDirector.AvailableGamesByGameName()
                .Where(g => g.Key != Patches.AutoSaveDirector_SaveGame.GuestWorldName)
                .Select(g => g.Value.OrderByDescending(s => s.saveTimestamp).First())
                .Where(s => !s.isInvalid)
                .OrderByDescending(s => s.saveTimestamp).Take(8).ToList();
            if (saves.Count == 0) { Text("You have no saves yet. Start a new game first."); return; }
            Text("Pick a save to host. Friends can join once it loads.");
            foreach (var save in saves) Button($"{save.displayName}, day {save.day + 1}", () => NativeMultiplayerMenu.HostSave(save));
        }

        private void JoinPage()
        {
            var client = SRSingleton<NetworkClient>.Instance;
            Text("Host's IP address");
            var row = Row();
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var b = NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, row, m_Octets[i].ToString(), () => NextOctet(index));
                b.name = "SRMP_Octet" + i;
                var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = 80;
                le.flexibleWidth = 0;
                b.gameObject.AddComponent<OctetStepper>().Init(this, index);
            }
            Text("Left and right change the number. A moves to the next one.");
            if (m_FieldTemplate != null)
            {
                m_AddressField = Instantiate(m_FieldTemplate, m_Column).GetComponent<InputField>();
                m_AddressField.gameObject.name = "SRMP_AddressField";
                Size(m_AddressField.transform, ButtonSize.x, ButtonSize.y * 1.3f);
                m_AddressField.gameObject.SetActive(true);
                m_AddressField.text = m_AddressText;
                m_AddressField.onValueChanged.AddListener(FieldChanged);
            }
            if (client.LookingForGameAt != null) Text($"Looking for a game at {client.LookingForGameAt}...");
            else Button("Join", () =>
            {
                string address = !string.IsNullOrWhiteSpace(m_AddressText) ? m_AddressText.Trim() : string.Join(".", m_Octets);
                PlayerPrefs.SetString("SRMP_IP", address);
                client.Join(address);
            }).name = "SRMP_Join";
        }

        private void NamePage()
        {
            Text("Name: " + m_NameDraft);
            Keyboard();
            bool valid = m_NameDraft.Length > 0 && NativeMultiplayerMenu.UsernamePattern.IsMatch(m_NameDraft);
            if (!valid) Text("Names start with a letter or _, and use only letters, numbers and _.");
            else Button("Done", SaveName);
        }

        private void SaveName()
        {
            if (!NativeMultiplayerMenu.UsernamePattern.IsMatch(m_NameDraft)) return;
            Globals.Username = m_NameDraft;
            PlayerPrefs.SetString("SRMP_Username", m_NameDraft);
            Show(Page.Home);
        }

        /// <summary>Enter or Space on a physical keyboard also submits the selected key; typing handles those keys instead.</summary>
        private UnityAction KeyAction(UnityAction action) => () =>
        {
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter) && !Input.GetKeyDown(KeyCode.Space)) action();
        };

        /// <summary>
        /// A phone-style QWERTY keyboard built from the game's buttons. Rows are centred, which gives the usual stagger;
        /// the d-pad moves between keys with automatic navigation. Shift capitalises the next letter, and is on while the name is empty.
        /// </summary>
        private void Keyboard()
        {
            const float key = 52, gap = 4, wide = 2 * key + gap;
            var board = new GameObject("SRMP_Keyboard", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            board.transform.SetParent(m_Column, false);
            Size(board.transform, 10 * (key + gap), 4 * (44 + gap));
            var rows = board.GetComponent<VerticalLayoutGroup>();
            rows.spacing = gap;
            rows.childAlignment = TextAnchor.UpperCenter;
            rows.childControlWidth = rows.childControlHeight = true;
            rows.childForceExpandWidth = rows.childForceExpandHeight = false;

            foreach (var letters in new[] { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "\u21E7ZXCVBNM_\b" })
            {
                var row = new GameObject("SRMP_KeyRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement)).transform;
                row.SetParent(board.transform, false);
                row.GetComponent<LayoutElement>().preferredHeight = 44;
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = gap;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                foreach (char c in letters)
                {
                    Button b;
                    if (c == '\u21E7') { b = NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, row, "Shift", KeyAction(() => m_Shift = !m_Shift)); b.name = "SRMP_KeyShift"; }
                    else if (c == '\b') { b = NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, row, "Delete", KeyAction(Backspace)); b.name = "SRMP_KeyDelete"; }
                    else
                    {
                        string label = char.IsLetter(c) && !m_Shift ? char.ToLower(c).ToString() : c.ToString();
                        b = NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, row, label, KeyAction(() => Type(label[0])));
                        b.name = "SRMP_Key" + c;
                    }
                    var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
                    le.minWidth = le.preferredWidth = c == '\u21E7' || c == '\b' ? wide : key;
                    le.flexibleWidth = 0;
                    b.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                }
            }
        }

        private static Selectable BottomMiddleKey(Transform keyboard)
        {
            var keys = keyboard.GetChild(keyboard.childCount - 1).GetComponentsInChildren<Selectable>();
            return keys[keys.Length / 2];
        }

        private void Backspace()
        {
            if (m_NameDraft.Length > 0) m_NameDraft = m_NameDraft.Substring(0, m_NameDraft.Length - 1);
            if (m_NameDraft.Length == 0) m_Shift = true;
        }

        private void NotHostingPage()
        {
            NameRow();
            Button("Host this game", () =>
            {
                if (!NetworkServer.Instance.StartServer())
                    NativeMultiplayerMenu.ShowError(NativeMultiplayerMenu.PortsInUse);
                m_ShowAddress = false;
            });
            Button("Open a port on my router (UPnP): " + (NetworkServer.UPnPEnabled ? "On" : "Off"), () => NetworkServer.UPnPEnabled = !NetworkServer.UPnPEnabled).name = "SRMP_UPnP";
        }

        private void HostingPage()
        {
            var server = NetworkServer.Instance;
            Text("Hosting on port " + server.Port);
            switch (server.PortMapping)
            {
                case NetworkServer.PortMappingStatus.Trying:
                    Text("Asking your router to open the port...");
                    break;
                case NetworkServer.PortMappingStatus.Open:
                    Text("Friends can join over the internet.");
                    if (server.PublicAddress != null)
                    {
                        if (m_ShowAddress) Text("Public address: " + server.PublicAddress);
                        Button(m_ShowAddress ? "Hide public address" : "Show public address", () => m_ShowAddress = !m_ShowAddress).name = "SRMP_ShowAddress";
                    }
                    break;
                default:
                    Text(server.PortMapping == NetworkServer.PortMappingStatus.Off
                        ? "Opening a port on your router is turned off. Only people on your home network can join."
                        : "Your router didn't open the port. Only people on your home network can join.");
                    Button("Playing over the internet", () => Application.OpenURL(NativeMultiplayerMenu.InternetPlayWiki));
                    break;
            }

            Text("Players");
            var guests = Globals.Players.Values.Where(p => p != null && !p.IsLocal).ToList();
            if (guests.Count == 0) Text("No one has joined yet.");
            foreach (var player in guests)
                Button("Kick " + player.Username, () => NativeMultiplayerMenu.Confirm($"Kick {player.Username} from the game?",
                    () => player.Connection?.Disconnect("kicked")));
            Button("Stop hosting", () => NativeMultiplayerMenu.Confirm("Stop hosting? Everyone else goes back to the main menu.",
                () => NetworkServer.Instance.Disconnect()));
        }

        private void GuestPage()
        {
            Text("You're a guest in this game.");
            Text("Players");
            foreach (var player in Globals.Players.Values.Where(p => p != null && !p.IsLocal)) Text(player.Username);
            Button("Leave game", () =>
            {
                Close();
                SRSingleton<PauseMenu>.Instance.Quit();
            });
        }

        private void NameRow()
        {
            Text("Name: " + Globals.Username);
            Button("Change name", () => Show(Page.Name));
        }

        private void TypeFromKeyboard()
        {
            foreach (char c in Input.inputString)
            {
                if (c == '\b') Backspace();
                else if (c == '\n' || c == '\r') SaveName();
                else if (char.IsLetterOrDigit(c) && c < 128 || c == '_') Type(c);
            }
        }

        private void Type(char c)
        {
            if (m_NameDraft.Length < 30) m_NameDraft += c;
            if (char.IsLetter(c)) m_Shift = false;
        }

        public void Step(int index, int delta)
        {
            m_Octets[index] = (m_Octets[index] + delta + 256) % 256;
            ShowOctets();
            if (m_AddressField != null) m_AddressField.text = string.Join(".", m_Octets);
        }

        private void ShowOctets()
        {
            for (int i = 0; i < 4; i++)
            {
                var octet = m_Column.Find("SRMP_Row/SRMP_Octet" + i);
                if (octet != null) octet.GetComponentInChildren<TMP_Text>().text = m_Octets[i].ToString();
            }
        }

        /// <summary>
        /// Up and down move between the column's items. The address row and the letter grid count as one
        /// item each: up and down leave them, and left and right stay inside (the grid keeps automatic navigation).
        /// </summary>
        private void LinkPage()
        {
            var groups = m_Column.Cast<Transform>()
                .Select(c => c.GetComponentsInChildren<Selectable>(false).Where(s => s.IsActive()).ToList())
                .Where(g => g.Count > 0).ToList();
            var keyboard = m_Column.Find("SRMP_Keyboard");
            for (int i = 0; i < groups.Count; i++)
            {
                if (keyboard != null && groups[i][0].transform.IsChildOf(keyboard)) continue;
                var above = i > 0 ? groups[i - 1][0] : null;
                if (above != null && keyboard != null && above.transform.IsChildOf(keyboard)) above = BottomMiddleKey(keyboard);
                foreach (var s in groups[i])
                {
                    var nav = s.navigation;
                    nav.mode = Navigation.Mode.Explicit;
                    nav.selectOnUp = above;
                    nav.selectOnDown = i < groups.Count - 1 ? groups[i + 1][0] : null;
                    nav.selectOnLeft = nav.selectOnRight = null;
                    s.navigation = nav;
                }
            }
        }

        private void NextOctet(int index)
        {
            var next = index < 3 ? m_Column.Find("SRMP_Row/SRMP_Octet" + (index + 1)) : m_Column.Find("SRMP_Join");
            if (next != null) EventSystem.current.SetSelectedGameObject(next.gameObject);
        }

        private void FieldChanged(string text)
        {
            m_AddressText = text;
            var parts = text.Trim().Split('.');
            if (parts.Length != 4) return;
            var values = new int[4];
            for (int i = 0; i < 4; i++)
                if (!int.TryParse(parts[i], out values[i]) || values[i] < 0 || values[i] > 255) return;
            values.CopyTo(m_Octets, 0);
            ShowOctets();
        }

        private Button Button(string label, UnityAction onClick) =>
            NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, m_Column, label, onClick);

        private void Text(string text)
        {
            var t = Instantiate(m_LabelTemplate.gameObject, m_Column).GetComponent<TMP_Text>();
            t.gameObject.SetActive(true);
            t.richText = false;
            t.text = text;
        }

        private Transform Row()
        {
            var row = new GameObject("SRMP_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(m_Column, false);
            Size(row.transform, ButtonSize.x, ButtonSize.y * 1.3f);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childControlWidth = layout.childControlHeight = true;
            return row.transform;
        }

        private Vector2 ButtonSize => ((RectTransform)m_ButtonTemplate.transform).rect.size;

        /// <summary>The column doesn't size its children, so anything new gets its size set here.</summary>
        private static void Size(Transform t, float width, float height)
        {
            ((RectTransform)t).sizeDelta = new Vector2(width, height);
            var le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.flexibleHeight = 0;
        }
    }

    /// <summary>One number of the IP address: left and right on the d-pad change it, holding speeds up.</summary>
    public class OctetStepper : MonoBehaviour, IMoveHandler
    {
        private MultiplayerScreen m_Screen;
        private int m_Index, m_Held;
        private float m_LastMove;

        public void Init(MultiplayerScreen screen, int index)
        {
            m_Screen = screen;
            m_Index = index;
        }

        public void OnMove(AxisEventData e)
        {
            if (e.moveDir != MoveDirection.Left && e.moveDir != MoveDirection.Right) return;
            m_Held = Time.unscaledTime - m_LastMove < 0.3f ? m_Held + 1 : 0;
            m_LastMove = Time.unscaledTime;
            int step = m_Held > 8 ? 10 : 1;
            m_Screen.Step(m_Index, e.moveDir == MoveDirection.Right ? step : -step);
            e.Use();
        }
    }
}
