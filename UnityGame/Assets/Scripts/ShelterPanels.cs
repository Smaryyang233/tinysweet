using System;
using System.Linq;
using TinySweet.Sim;
using UnityEngine;

namespace TinySweet.UnityGame
{
    public sealed partial class SettlementOverviewHud
    {
        private static readonly string[] Tabs = { "东侧市集", "生活 · 07-B", "居民与打听", "个人手记", "12 聚落总览" };
        private static readonly string[] Activities = { "睡眠", "工作", "赶集", "用餐", "休息" };
        private const int PageSize = 20;
        private int _directoryPage;
        private Font _uiFont;
        private Texture2D _paper;
        private GUIStyle _panel, _title, _body, _button, _selected;

        private static string Stamp(int t) => $"第 {t / 1440 + 1} 天  {t / 60 % 24:00}:{t % 60:00}";
        private void Styles()
        {
            if (_paper != null) return;
            _uiFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian", "Arial Unicode MS" }, 16);
            Font face = _uiFont != null ? _uiFont : GUI.skin.font;
            _paper = new Texture2D(1, 1);
            _paper.SetPixel(0, 0, new Color(0.055f, 0.085f, 0.093f, 0.96f));
            _paper.Apply();
            _panel = new GUIStyle { padding = new RectOffset(18, 18, 12, 12) };
            _panel.normal.background = _paper;
            _body = new GUIStyle(GUI.skin.label) { font = face, fontSize = 15, wordWrap = true, richText = false };
            _body.normal.textColor = new Color(0.86f, 0.9f, 0.88f);
            _title = new GUIStyle(_body) { fontStyle = FontStyle.Bold, fontSize = 17 };
            _title.normal.textColor = new Color(1, 0.79f, 0.43f);
            _button = new GUIStyle(GUI.skin.button)
            {
                font = face, fontSize = 15, wordWrap = true, richText = false,
                padding = new RectOffset(10, 10, 7, 7), alignment = TextAnchor.MiddleLeft
            };
            _selected = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _selected.normal.textColor = _title.normal.textColor;
        }

        private void Heading(string text)
        {
            GUILayout.Space(7);
            GUILayout.Label(text, _title);
        }

        private void Line(string text) => GUILayout.Label(text, _body);

        private void Button(string label, Action action, bool enabled = true, bool selected = false)
        {
            bool prior = GUI.enabled;
            GUI.enabled = prior && enabled;
            bool click = GUILayout.Button(label, selected ? _selected : _button, GUILayout.ExpandWidth(true));
            GUI.enabled = prior;
            if (!click) return;
            action();
            // Page, inventory and journal actions can change the number of controls mid-event.
            GUIUtility.ExitGUI();
        }

        public string Hint()
        {
            string notice = Time.unscaledTime < _messageUntil && _message.Length > 0 ? _message : "";
            switch (Target(out int id))
            {
                case Page.Residents: return $"E   向{World.Neighbors[id - 1].Name}打听    {notice}";
                case Page.Market: return "E   东侧市集   /   炊事摊、委托与收货    " + notice;
                case Page.Home: return "E   进入 07-B 宿舍   /   休息与储物    " + notice;
            }
            if (notice.Length > 0) return notice;
            if (Hall == null || !Hall.IsBound) return "Tab   12 聚落总览与个人手记";
            return $"东侧炊事摊  {Vector3.Distance(Position, Hall.Market):0} m        南侧宿舍  {Vector3.Distance(Position, Hall.Entrance):0} m        靠近按 E";
        }

        private void OnGUI()
        {
            if (runtime == null || Sim == null || playerController == null || Lore == null) return;
            Styles();
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 600f, 1.35f);
            if (scale <= 0) return;
            float width = Mathf.Min(Screen.width / scale - 32, 1150);
            float height = Mathf.Min(Screen.height / scale - 32, 800);
            Matrix4x4 previous = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
#if UNITY_EDITOR
                if (_exitProbe) GUIUtility.ExitGUI();
#endif
                DrawPanel(scale, width, height);
            }
            finally
            {
                GUI.matrix = previous;
            }
        }

        private void DrawPanel(float scale, float width, float height)
        {
            float x = (Screen.width / scale - width) * 0.5f;
            string area = runtime.NearbySettlementIndex >= 0 ? runtime.GetActiveSummary().Name : "荒原";
            string status = $"{area}     /     {Stamp(Sim.Minutes)}     /     {Sim.Credits} 券     /     今日净收 {Sim.TodayNet:+0;-0;0}";
            if (!IsOpen)
            {
                GUILayout.BeginArea(new Rect(x, 14, width, 78), _panel);
                string stance = playerController.IsCrouching ? "潜行" : playerController.IsSprinting ? "奔跑" : "步行";
                GUILayout.Label($"{status}     /     {stance}", _title);
                Line("WASD 移动   Shift 跑   C 潜行   右键或 Q/R 转向   滚轮缩放   Tab 面板   T / Shift+T 推进   F5 存档   F9 读档");
                GUILayout.EndArea();
                GUI.Box(new Rect(x, Screen.height / scale - 72, width, 52), GUIContent.none, _panel);
                GUI.Label(new Rect(x + 18, Screen.height / scale - 60, width - 36, 36), Hint(), _title);
            }
            else
            {
                GUILayout.BeginArea(new Rect(x, (Screen.height / scale - height) / 2, width, height), _panel);
                GUILayout.BeginHorizontal();
                GUILayout.Label(status, _title, GUILayout.ExpandWidth(true));
                Button("+10 分", () => runtime.AdvanceMinutes(10));
                Button("+60 分", () => runtime.AdvanceMinutes(60));
                Button(Sim.Town.Room ? "离开宿舍  Esc" : "关闭  Esc", Close);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                for (int i = 0; i < Tabs.Length; i++)
                {
                    Page page = (Page)i;
                    Button($"{i + 1:00}   {Tabs[i]}", () => Show(page), true, CurrentPage == page);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(8);
                GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
                _sideScroll = GUILayout.BeginScrollView(_sideScroll, GUILayout.Width(width * 0.36f));
                DrawSide();
                GUILayout.EndScrollView();
                GUILayout.Space(16);
                _scroll = GUILayout.BeginScrollView(_scroll);
                DrawDetails();
                GUILayout.EndScrollView();
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
                Line(_message.Length > 0 ? _message : "Tab 切换分页   /   Esc 返回   /   F5 保存   /   F9 读取");
                GUILayout.EndArea();
            }
        }

        private void DrawSide()
        {
            switch (CurrentPage)
            {
                case Page.Market:
                    Heading("市集公告");
                    Line(Sim.Bulletin);
                    Button("抄入手记", SyncBulletin, Local);
                    Heading("街坊班次");
                    for (int i = 0; i < World.Neighbors.Length; i++)
                    {
                        int id = i + 1;
                        Button(ShiftLine(i), () => { SelectResident(id); SetDirectoryPage(0); Show(Page.Residents); });
                    }
                    break;
                case Page.Home:
                    Heading("南侧宿舍  /  07-B");
                    Line("每晚床位 4 券，伙食 8 券。");
                    if (!CanUseRoom) Line("关闭面板，靠近宿舍门或床柜按 E 进房。");
                    else Line(Sim.Town.Fed ? "今日伙食已备好。" : "可用一份炖菜抵今日伙食。");
                    Button("留一份炖菜作伙食", () => Trade(Deal.Board), CanUseRoom);
                    Button("睡到明早 07:00", () => Trade(Deal.Sleep), CanUseRoom);
                    if (CanUseRoom)
                    {
                        Heading("储物柜  /  点击取出");
                        if (!Sim.Children(Gear.Stash).Any()) Line("柜内暂无物品");
                        foreach (long id in Sim.Children(Gear.Stash))
                            Button($"取出   #{id}  {Sim.Label(id)}", () => MoveLocker(id, false));
                        Heading("随身物品  /  容器连同内容存入");
                        foreach (long id in Sim.Places.Keys.Where(Sim.Carried))
                            Button($"存入   #{id}  {Sim.Label(id)}", () => MoveLocker(id, true));
                    }
                    break;
                case Page.Residents:
                    Heading($"居民目录  /  {World.Population} 人");
                    GUILayout.BeginHorizontal();
                    Button("街坊", () => SetDirectoryPage(0));
                    Button("−10", () => SetDirectoryPage(_directoryPage - 10), _directoryPage > 0);
                    Button("+10", () => SetDirectoryPage(_directoryPage + 10), _directoryPage < LastPage);
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                    Button("上一页", () => SetDirectoryPage(_directoryPage - 1), _directoryPage > 0);
                    Line($"{_directoryPage + 1} / {LastPage + 1}");
                    Button("下一页", () => SetDirectoryPage(_directoryPage + 1), _directoryPage < LastPage);
                    GUILayout.EndHorizontal();
                    foreach (int id in DirectoryIds())
                    {
                        var p = Sim.Profile(id);
                        Button($"#{id:0000}   {p.Name}   ·   {p.Settlement}", () => SelectResident(id), true, id == _resident);
                    }
                    break;
                case Page.Journal:
                    Heading($"个人手记  /  {Sim.Journal.Count} 条");
                    Line("仅记录亲历与主动打听的消息。旧消息保留获知时的内容。");
                    Button("同步市集公告", SyncBulletin, Local);
                    Button("前往居民页打听", () => Show(Page.Residents));
                    break;
                case Page.Settlements:
                    Heading($"聚落名录  /  共 {Sim.People.Length} 人");
                    foreach (var s in runtime.Summaries)
                    {
                        string tag = runtime.NearbySettlementIndex == s.Index ? "所在" :
                            runtime.Streamer != null && runtime.Streamer.IsSettlementLoaded(s.Index) ? "已加载" : "";
                        Button($"{s.Index:00}   {s.Name}   ·   {s.ResidentCount} 人   {tag}",
                            () => { runtime.SelectSettlement(s.Index); _scroll = Vector2.zero; }, true,
                            runtime.SelectedSettlementIndex == s.Index);
                    }
                    break;
            }
        }

        private void DrawDetails()
        {
            switch (CurrentPage)
            {
                case Page.Market: DrawMarket(); break;
                case Page.Home:
                    Heading($"收支账本   /   最近 {Sim.Town.Book.Count} 笔，最多 40 笔");
                    Line($"开账 {Sim.Town.Opening} 券    ·    累计救济 {Sim.Town.Relief} 券");
                    foreach (var e in Sim.Town.Book)
                        Line($"{Stamp(e.When)}   {e.Text}    {e.Change:+0;-0;0} 券    余 {e.Balance}");
                    break;
                case Page.Residents: DrawResident(); break;
                case Page.Journal:
                    if (Sim.Journal.Count == 0) Line("尚无记录。向街坊打听，或同步今天的市集公告。");
                    foreach (var n in Sim.Journal)
                    {
                        string topic = n.Topic == Topic.Lost ? $"失物 #{n.ItemId}" : n.Topic == Topic.Market ? "市集" : "远方";
                        Heading($"{topic}    /    {(n.Evidence == Evidence.Witnessed ? "目击" : "转述")}    ·    {n.Source}");
                        Line(n.Text);
                        Line($"发生  {Stamp(n.Happened)}    ·    获知  {Stamp(n.Learned)}");
                    }
                    break;
                case Page.Settlements: DrawSettlement(); break;
            }
        }

        public string ShiftLine(int index)
        {
            var n = World.Neighbors[index];
            return $"{n.Name}   {n.Job}   {n.Start:00}–{n.End:00} 时\n{(Sim.Working(index) ? "在岗" : "离岗")}   ·   {Sim.Routine(index)}";
        }

        private void DrawMarket()
        {
            if (!CanTrade) Line("交易需靠近东侧炊事摊。关闭面板，走近后按 E。");
            var town = Sim.Town;
            Heading("补给摊   /   点击购买一份");
            void Offer(string label, Deal deal) => Button(label, () => Trade(deal), CanTrade);
            GUILayout.BeginHorizontal();
            Offer($"鲜蔬  {Sim.VegPrice} 券 · 余 {town.Greens}", Deal.Greens);
            Offer($"零件  10 券 · 余 {town.Parts}", Deal.Parts);
            Offer($"水  4 券 · 余 {town.Water}", Deal.Water);
            GUILayout.EndHorizontal();
            Line($"随身    鲜蔬 {Sim.Have(Goods.Greens)}    零件 {Sim.Have(Goods.Parts)}    饮用水 {Sim.Have(Goods.Water)}    炖菜 {Sim.Have(Goods.Stew)}");
            Heading(town.Stove ? "林岚的厨房   /   炉具就绪" : "林岚的厨房   /   等待修炉");
            Offer($"替林岚修炉   ·   1 份零件   /   {Sim.WorkMinutes} 分钟", Deal.Repair);
            Offer("做炖菜   ·   鲜蔬与水各一份", Deal.Cook);
            Offer($"交付晚市炖菜   ·   现价 {Sim.DinnerPrice} 券   /   已交 {town.Dinner} 份，上限 {Sim.DinnerLimit}", Deal.Dinner);
            Heading("街坊委托");
            Offer(town.Assisted ? "今日送菜委托已完成" : "接下并完成送菜委托   ·   许禾与程露", Deal.Help);
            Offer($"交付{Gear.Info(Sim.Wanted).Name}   ·   {Sim.Bid} 券   /   剩余 {Sim.LeftOrders} 单", Deal.Supply);
            Offer("等候市集", Deal.Wait);
            Heading($"陈叔收货   /   今日已收 {town.BoughtBack} 件");
            foreach (var good in World.SaleGoods)
                Button($"卖出一份{Gear.Info(good).Name}   ·   {World.Salvage(good)} 券   /   随身 {Sim.Have(good)}",
                    () => Trade(Deal.Sell, good), CanTrade && Sim.Have(good) > 0);
        }

        private int LastPage => (World.Population - 1) / PageSize;
        public void SetDirectoryPage(int page)
        {
            _directoryPage = Mathf.Clamp(page, 0, LastPage);
            _sideScroll = Vector2.zero;
        }

        public int[] DirectoryIds()
        {
            int start = _directoryPage * PageSize;
            return Enumerable.Range(start + 1, Math.Min(PageSize, World.Population - start)).ToArray();
        }

        public string InquiryLabel(long id) => Sim.CanInquire(id) ? $"#{id}   {Sim.Label(id)}" : "";

        private void DrawResident()
        {
            var p = Sim.Profile(_resident);
            Heading($"#{p.Id}   {p.Name}    /    {p.Occupation}");
            Line($"{p.Settlement}   ·   {p.District}    /    {Activities[(int)p.State]}");
            Line($"{p.Personality}   ·   {p.Goal}");
            Line($"工作 {p.Workdays} 天    交易 {p.Trades} 次    迁居 {p.Moves} 次");
            Heading("快捷打听   /   自动记入个人手记");
            if (!Local) Line("请返回第七避难所大厅再打听。");
            GUILayout.BeginHorizontal();
            Button("市集动态", () => Ask(Topic.Market), Local);
            Button("远方传闻", () => Ask(Topic.Distant), Local);
            GUILayout.EndHorizontal();
            Heading("失物   /   先指定一件物品");
            var ids = Sim.InquiryIds();
            if (ids.Length == 0) Line("暂无可打听的失物。");
            foreach (long id in ids)
                Button(InquiryLabel(id), () => SelectItem(id), true, id == _item);
            Button("打听选中失物", () => Ask(Topic.Lost), Local && _item > 0 && Sim.CanInquire(_item));
            Heading("熟人   /   点击查看档案");
            foreach (var r in Sim.Relations(p.Id))
                Button($"#{r.Id}   {r.Name}   ·   交情 {r.Strength}",
                    () => { SetDirectoryPage((r.Id - 1) / PageSize); SelectResident(r.Id); });
        }

        private void DrawSettlement()
        {
            var s = runtime.Summaries[runtime.SelectedSettlementIndex];
            if (s.Index >= Lore.Length)
            {
                Line("聚落资料暂不可用，按 Esc 返回。");
                return;
            }
            var lore = Lore[s.Index];
            Heading($"{s.Index:00}   {s.Name}   /   {s.RegionTag}   ({s.WorldPosition.x:0}, {s.WorldPosition.z:0}) m");
            Line(lore.geography);
            Line("产业    " + string.Join("  /  ", lore.industries));
            Line("特产    " + string.Join("  /  ", lore.specialties));
            foreach (var district in lore.districts)
            {
                Heading(district.name);
                Line(district.description);
            }
            Heading("市集布告   /   当地风物");
            foreach (string a in lore.marketAnnouncements) Line(a);
            Heading("传闻范例   /   不计入个人手记");
            for (int i = 0; i < lore.rumorTemplates.Length; i++)
            {
                string sample = lore.rumorTemplates[i]
                    .Replace("{resident}", "一位街坊")
                    .Replace("{district}", lore.districts[i % lore.districts.Length].name)
                    .Replace("{item}", lore.specialties[i % lore.specialties.Length]);
                Line(sample);
            }
            Heading($"居民动态    /    {s.ResidentCount} 人");
            Line($"工作 {s.Working}   赶集 {s.Market}   用餐 {s.Eating}   休息 {s.Resting}   睡眠 {s.Sleeping}");
            foreach (var r in s.SampleResidents)
                Line($"#{r.Id}   {r.Name}   ·   {r.District}   ·   {r.Occupation}   ·   {Activities[(int)r.State]}");
        }
    }
}
