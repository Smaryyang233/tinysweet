using System;
using System.IO;
using System.Linq;
using TinySweet.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinySweet.UnityGame
{
    [DefaultExecutionOrder(-50)]
    public sealed partial class SettlementOverviewHud : MonoBehaviour
    {
        public enum Page { Market, Home, Residents, Journal, Settlements }

        [SerializeField] private SocietyRuntime runtime;
        [SerializeField] private ThirdPersonController playerController;
        private ThirdPersonCamera _camera;
        private CursorLockMode _priorLock;
        private bool _priorCursor, _priorMovement, _priorCamera;
        private int _resident = 1;
        private long _item;
        private string _message = "";
        private float _messageUntil;
        private Vector2 _scroll, _sideScroll;

        public bool IsOpen { get; private set; }
        public Page CurrentPage { get; private set; }
        public SettlementLore[] Lore { get; private set; }
        public string Message => _message;
        public long SelectedItem => _item;
        public int SelectedResident => _resident;
        public bool HasOwnedDynamicFont => _uiFont != null;

        private World Sim => runtime.World;
        private Vector3 Position => playerController.transform.position;
        private ShelterInterior Hall => ShelterInterior.Current;
        private bool Local => Hall != null && Hall.IsBound && Hall.InHall(Position)
                              && !Sim.Raid.Active && Sim.Pending == null;
        public bool CanTrade => Local && Hall.AtMarket(Position) && !Sim.Town.Room;
        public bool CanUseRoom => Local && Sim.Town.Room && Hall.AtBed(Position);
        private bool AtDoor => Local && !Sim.Town.Room && Hall.AtDorm(Position);

        public void Configure(SocietyRuntime societyRuntime, ThirdPersonController controller = null)
        {
            runtime = societyRuntime;
            playerController = controller;
            _camera = FindFirstObjectByType<ThirdPersonCamera>();
        }

        private void Start()
        {
            Configure(runtime != null ? runtime : SocietyRuntime.Current,
                playerController != null ? playerController : FindFirstObjectByType<ThirdPersonController>());
            try
            {
                Lore =
#if UNITY_EDITOR
                    SmokeLoreJson != null ? SettlementLore.Parse(SmokeLoreJson) :
#endif
                    SettlementLore.Load();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"聚落资料加载失败 · {error.Message}");
                Lore = Array.Empty<SettlementLore>();
            }
        }

        private void OnDisable() => Close();
        private void OnDestroy()
        {
            Close();
            if (_uiFont != null) Destroy(_uiFont);
            if (_paper != null) Destroy(_paper);
            _uiFont = null;
            _paper = null;
        }

        private void Notify(string text)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + 5;
        }

        private void Show(Page page, bool preserveMessage = false)
        {
            if (!IsOpen)
            {
                _priorLock = Cursor.lockState;
                _priorCursor = Cursor.visible;
                _priorMovement = playerController.enabled;
                _priorCamera = _camera != null && _camera.enabled;
                playerController.StopMotion();
                playerController.enabled = false;
                if (_camera != null) _camera.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                IsOpen = true;
            }
            CurrentPage = page;
            _scroll = _sideScroll = Vector2.zero;
            if (!preserveMessage) _message = "";
        }

        // One resolver for both the prompt and E. Use the closest usable interaction,
        // including the bed as a separate entrance. A tie favors the fixed station.
        private Page? Target(out int id)
        {
            id = 0;
            if (!Local || Sim.Town.Room) return null;
            Page? result = CanTrade ? Page.Market : AtDoor ? Page.Home : (Page?)null;
            float nearest = CanTrade ? Vector3.Distance(Position, Hall.Market) :
                AtDoor ? Mathf.Min(Vector3.Distance(Position, Hall.Entrance), Vector3.Distance(Position, Hall.Bedside)) : 2.2f;
            foreach (var neighbor in Hall.Residents)
            {
                if (neighbor == null || !neighbor.isActiveAndEnabled) continue;
                neighbor.Refresh(Sim);
                float distance = Vector3.Distance(Position, neighbor.transform.position);
                if (distance >= nearest || distance > 2.2f) continue;
                nearest = distance;
                result = Page.Residents;
                id = neighbor.Id;
            }
            return result;
        }

        private void Warp(Vector3 point)
        {
            var capsule = playerController.GetComponent<CharacterController>();
            bool active = capsule.enabled;
            capsule.enabled = false;
            playerController.transform.position = point + Vector3.up * 0.05f;
            capsule.enabled = active;
            if (_camera != null) _camera.SnapToTarget();
            runtime.UpdateProximity();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _restoreRoom = false;
            if (runtime != null && Sim != null && Sim.Town.Room && Sim.ToggleRoom() && playerController != null
                && Hall != null && Hall.AtBed(Position))
                Warp(Hall.Entrance + Vector3.forward * 1.2f);
            if (playerController != null) playerController.enabled = _priorMovement;
            if (_camera != null) _camera.enabled = _priorCamera;
            Cursor.lockState = _priorLock;
            Cursor.visible = _priorCursor;
        }

        private void Update()
        {
            if (runtime == null || Sim == null || playerController == null) return;
            if (_restoreRoom && Hall != null && Sim.Town.Room) RestoreRoom();

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) HandleKey(Key.Escape);
            else if (kb.tabKey.wasPressedThisFrame) HandleKey(Key.Tab);
            else if (kb.f5Key.wasPressedThisFrame) HandleKey(Key.F5);
            else if (kb.f9Key.wasPressedThisFrame) HandleKey(Key.F9);
            else if (kb.eKey.wasPressedThisFrame) HandleKey(Key.E);
            else if (kb.tKey.wasPressedThisFrame) HandleKey(Key.T, kb.shiftKey.isPressed);
        }

        public void HandleKey(Key key, bool shift = false)
        {
            switch (key)
            {
                case Key.Escape: Close(); break;
                case Key.Tab:
                    if (!IsOpen) Show(Page.Market);
                    else if (CurrentPage == Page.Settlements) Close();
                    else Show(CurrentPage + 1);
                    break;
                case Key.E:
                    if (IsOpen) break;
                    Page? target = Target(out int id);
                    if (target == Page.Residents)
                    {
                        SelectResident(id);
                        SetDirectoryPage(0);
                        Show(Page.Residents);
                    }
                    else if (target == Page.Market) Show(Page.Market);
                    else if (target == Page.Home && Sim.ToggleRoom())
                    {
                        Warp(Hall.Bedside);
                        Show(Page.Home);
                    }
                    else Notify("请靠近街坊、东侧炊事摊或南侧 07-B 宿舍门。");
                    break;
                case Key.T:
                    if (!IsOpen) runtime.AdvanceMinutes(shift ? 60 : 10);
                    break;
                case Key.F5:
                case Key.F9:
                    SaveOrLoad(key == Key.F5);
                    break;
            }
        }

        private bool _restoreRoom;
        private void RestoreRoom()
        {
            _restoreRoom = false;
            Warp(Hall.Bedside);
            Show(Page.Home, preserveMessage: true);
        }

#if UNITY_EDITOR
        public string SmokeSavePath { get; set; }
        public string SmokeLoreJson { get; set; }
        private bool _exitProbe;
        public bool SmokeRestoredMatrix { get; private set; }
        public void ProbeExitGUI()
        {
            var prior = GUI.matrix;
            _exitProbe = true;
            try { OnGUI(); }
            catch (ExitGUIException) { SmokeRestoredMatrix = GUI.matrix == prior; }
            finally { _exitProbe = false; }
        }
#endif
        private void SaveOrLoad(bool save)
        {
            try
            {
                string path =
#if UNITY_EDITOR
                    SmokeSavePath ??
#endif
                    Path.Combine(Application.persistentDataPath, "shelter07.json");
                if (save)
                {
                    Saves.Save(Sim, path);
                    Notify("已保存 · " + Stamp(Sim.Minutes));
                    return;
                }

                bool wasInside = Sim.Town.Room;
                bool backup = runtime.LoadWorld(path);
                _item = 0;
                _resident = 1;
                _directoryPage = 0;
                _scroll = _sideScroll = Vector2.zero;
                _restoreRoom = Sim.Town.Room;
                if (_restoreRoom)
                {
                    if (Hall != null) RestoreRoom();
                    else Warp(WorldMapCatalog.GetSettlement(0).WorldPosition);
                }
                else if (wasInside && Hall != null) Warp(Hall.Entrance + Vector3.forward * 1.2f);
                Notify((backup ? "已从 .bak 备份恢复 · " : "已读取 · ") + Stamp(Sim.Minutes));
            }
            catch (Exception e)
            {
                Notify((save ? "存档失败" : "读取失败，保留当前进度") + " · " + e.GetType().Name);
            }
        }

        public bool Trade(Deal deal, Goods item = Goods.Meal)
        {
            bool home = deal == Deal.Sleep || deal == Deal.Board;
            if (!IsOpen || (home ? CurrentPage != Page.Home || !CanUseRoom : CurrentPage != Page.Market || !CanTrade))
                return false;
            string reason = Sim.Trade(deal, item);
            if (reason.Length > 0)
            {
                Notify(reason);
                return false;
            }
            runtime.RefreshSummaries();
            Notify(deal == Deal.Sleep ? "已睡到次日 07:00，结算详见账本。" : Sim.Town.Book[0].Text);
            return true;
        }

        public bool MoveLocker(long id, bool store)
        {
            if (!IsOpen || CurrentPage != Page.Home || !CanUseRoom) return false;
            // Recover also supports lost items. The dorm only accepts actual locker contents.
            bool moved = store ? Sim.Store(id) : Sim.Children(Gear.Stash).Contains(id) && Sim.Recover(id);
            Notify(moved ? (store ? "已存入 " : "已取出 ") + Sim.Label(id) : "存取失败，请检查随身空间。");
            return moved;
        }

        public void SelectResident(int id)
        {
            if (id < 1 || id > World.Population) return;
            _item = 0;
            _resident = id;
            _message = "";
            _scroll = Vector2.zero;
        }

        public void SelectItem(long id)
        {
            _message = "";
            _item = id > 0 && Sim.CanInquire(id) ? id : 0;
        }

        public JournalEntry Ask(Topic topic)
        {
            if (!IsOpen || CurrentPage != Page.Residents || !Local) return null;
            long id = topic == Topic.Lost ? _item : 0;
            if (topic == Topic.Lost && (id <= 0 || !Sim.CanInquire(id))) return null;
            var note = Sim.Ask(_resident, topic, id, out bool added);
            Notify(note == null ? "对方没有听说相关消息。" :
                (added ? "已入记" : "已记录") + " · " + note.Source + "  " + note.Text);
            return note;
        }

        public void SyncBulletin()
        {
            if (!IsOpen || !Local || (CurrentPage != Page.Journal && CurrentPage != Page.Market)) return;
            Sim.SyncBulletin(out bool added);
            Notify(added ? "市集公告已写入手记。" : "手记已有这条公告。");
        }
    }
}
