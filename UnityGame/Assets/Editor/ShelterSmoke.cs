using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using TinySweet.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Page = TinySweet.UnityGame.SettlementOverviewHud.Page;

namespace TinySweet.UnityGame.Editor
{
    internal sealed class HudSmokeWindow : UnityEditor.EditorWindow
    {
        public SettlementOverviewHud Hud;
        private void OnGUI()
        {
            if (Event.current.type == EventType.ExecuteCommand && Event.current.commandName == "TestExitGUI") Hud.ProbeExitGUI();
        }
    }

    public static partial class CoreSmoke
    {
        private static IEnumerator _gameplay;
        private static int _lastFrame;

        private static void WalkUp(Vector3 point)
        {
            var capsule = _controller.GetComponent<CharacterController>();
            capsule.enabled = false;
            _controller.transform.position = point + Vector3.up * 0.05f;
            capsule.enabled = true;
            Physics.SyncTransforms();
            _runtime.UpdateProximity();
        }

        private static IEnumerator VerifyGameplay()
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>();
            var camera = UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>();
            var hall = ShelterInterior.Current;
            Check(hall != null && hall.gameObject.scene == _streamer.GetLoadedScene(0), "Missing reloaded interaction bindings");
            Check(hud.Lore.Length == 12, "Expected all 12 lore entries");
            foreach (var lore in hud.Lore)
            {
                _runtime.SelectSettlement(lore.id);
                Check(_runtime.Summaries[_runtime.SelectedSettlementIndex].Name == lore.name &&
                    !string.IsNullOrWhiteSpace(lore.geography) && lore.industries.Length > 0 && lore.specialties.Length > 0 &&
                    lore.districts.Length == 3 && lore.districts.All(d => d.name.Length > 0 && d.description.Length > 0) &&
                    lore.rumorTemplates.Length > 0 && lore.marketAnnouncements.Length > 0, $"Lore incomplete for {lore.id}");
            }
            _runtime.SelectSettlement(0);
            Debug.Log("TinySweet PASS Lore settlements=12 geography industries specialties districts=36 rumorTemplates marketAnnouncements");

            var world = _runtime.World;
            string temp = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "TinySweetSmoke-" + Guid.NewGuid().ToString("N")));
            string path = Path.Combine(temp, "slot.json");
            hud.SmokeSavePath = path;
            // The batch editor has no focused Game View. Route our virtual keyboard for this test only.
            var focus = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                var probe = new GameObject("LoreFailureProbe");
                var fallback = probe.AddComponent<SettlementOverviewHud>();
                fallback.Configure(_runtime, _controller);
                fallback.SmokeLoreJson = "  ";
                yield return null;
                yield return null;
                Check(fallback.Lore?.Length == 0, "Lore fallback unavailable");
                {
                    // A batch editor has no Game view. Dispatch a real IMGUI event to the HUD.
                    var window = ScriptableObject.CreateInstance<HudSmokeWindow>();
                    try
                    {
                        window.Hud = fallback;
                        window.ShowUtility();
                        window.SendEvent(new Event { type = EventType.ExecuteCommand, commandName = "TestExitGUI" });
                    }
                    finally { window.Close(); }
                }
                Check(fallback.SmokeRestoredMatrix, "ExitGUI matrix restoration");
                fallback.HandleKey(Key.Tab);
                Check(fallback.IsOpen && !_controller.enabled, "Fallback panel cannot open");
                var uninitialized = new GameObject("UninitializedWorld");
                uninitialized.SetActive(false);
                var emptyRuntime = uninitialized.AddComponent<SocietyRuntime>();
                Check(emptyRuntime.World == null, "Null world fixture");
                fallback.Configure(emptyRuntime, _controller);
                fallback.HandleKey(Key.Escape);
                Check(_controller.enabled && !fallback.IsOpen, "Null world trapped movement");
                UnityEngine.Object.DestroyImmediate(probe);
                UnityEngine.Object.DestroyImmediate(uninitialized);
                Debug.Log("TinySweet PASS HudRecovery blankLore Start Tab Esc nullWorld ExitGUI matrixRestored=True");
                var priorLock = Cursor.lockState;
                bool priorVisible = Cursor.visible;
                hud.HandleKey(Key.E);
                Check(!hud.IsOpen, "E worked from spawn");
                hud.HandleKey(Key.Tab);
                Check(!hud.Trade(Deal.Parts), "Remote market trade");
                hud.HandleKey(Key.Tab);
                Check(!hud.Trade(Deal.Sleep) && !hud.MoveLocker(1001, true), "Remote dorm access");
                hud.HandleKey(Key.Escape);

                var people = hall.Residents.OrderBy(r => r.Id).ToArray();
                foreach (var person in people)
                {
                    person.Refresh(world);
                    WalkUp(person.transform.position + person.transform.forward * .7f);
                    Check(hud.Hint().Contains(World.Neighbors[person.Id - 1].Name), "E prompt target " + person.Id);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                    yield return null;
                    yield return null;
                    Check(hud.IsOpen && hud.CurrentPage == Page.Residents && hud.SelectedResident == person.Id &&
                        hud.SelectedItem == 0 && hud.Ask(Topic.Lost) == null && world.Journal.Count == 0,
                        "E quick inquiry identity, privacy or duplicate input " + person.Id);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    hud.Close();
                    yield return null;
                }
                Debug.Log("TinySweet PASS ResidentE keyEvents=6 prompts=6 noAutoInquiry=True");
                Vector3 resting = people[3].transform.position;
                foreach (var frame in CaptureViews(camera)) yield return frame;

                // Reachable aisle beside the structural column, in front of the actual kitchen counter.
                WalkUp(hall.Market + new Vector3(-1.2f, 0, -1.4f));
                Check(hud.Hint().Contains("东侧市集"), "Kitchen E target lost");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E, Key.W));
                yield return null;
                yield return null;
                Check(hud.IsOpen && hud.CurrentPage == Page.Market && hud.CanTrade &&
                    !_controller.enabled && !camera.enabled && Cursor.visible && Cursor.lockState == CursorLockMode.None,
                    $"Market open={hud.IsOpen} range={hud.CanTrade} pos={_controller.transform.position} camera={camera.enabled} cursor={Cursor.visible}/{Cursor.lockState} E={keyboard.eKey.isPressed} current={Keyboard.current == keyboard}");
                var pausedPosition = _controller.transform.position;
                float yaw = camera.Yaw;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Q, Key.T));
                yield return null;
                yield return null;
                Check(_controller.transform.position == pausedPosition && camera.Yaw == yaw && world.Minutes == 420,
                    "Panel leaked movement, time or camera input");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                string firstBulletin = world.Bulletin;
                Check(World.Neighbors.Length == 6 && Enumerable.Range(0, 6).All(i =>
                    hud.ShiftLine(i).Contains(ExpectedNeighbors[i]) && hud.ShiftLine(i).Contains(world.Routine(i))), "Six neighbor shifts");
                Check(!world.Working(3) && hud.Trade(Deal.Parts) && world.Have(Goods.Parts) == 1 &&
                    hud.Trade(Deal.Repair) && world.Town.Stove && world.Working(3) && hud.ShiftLine(0).Contains("厨房备餐"),
                    "Parts, stove repair or shift transition");
                people[3].Refresh(world);
                Check(people[3].transform.position != resting && people[3].Badge.text.Contains("采购送货"),
                    "Courier did not go to work");
                Check(hud.Trade(Deal.Greens) && hud.Trade(Deal.Water) && hud.Trade(Deal.Cook) &&
                    world.Have(Goods.Stew) == 1, "Market cooking");
                Check(hud.Trade(Deal.Help) && world.Town.Trusted && firstBulletin != world.Bulletin, "Delivery commission");
                Check(hud.Trade(Deal.Parts) && hud.Trade(Deal.Supply) && world.Town.Delivered == 1 &&
                    hud.Trade(Deal.Water) && hud.Trade(Deal.Sell, Goods.Water) && world.Town.BoughtBack == 1, "Supply and resale");
                Check(hud.Trade(Deal.Wait) && world.Time == 1020 && hud.ShiftLine(0).Contains("晚市出餐") &&
                    hud.Trade(Deal.Dinner) && world.Town.Dinner == 1 && world.Have(Goods.Stew) == 0, "Evening dinner");
                hud.SyncBulletin();
                Check(world.Journal[0].Text == world.Bulletin, "Bulletin sync");
                Debug.Log("TinySweet PASS EastMarket E parts repair greens water cook help supply sell dinner shifts=6 bulletin");
                yield return null;

                hud.HandleKey(Key.Escape);
                Check(_controller.enabled && camera.enabled && Cursor.lockState == priorLock && Cursor.visible == priorVisible,
                    "Movement, camera or cursor not restored");
                Debug.Log("TinySweet PASS PanelInput E/W/Q/T distance guards and cursor restore");
                WalkUp(hall.Entrance + Vector3.forward);
                hud.HandleKey(Key.E);
                Check(hud.CurrentPage == Page.Home && hud.CanUseRoom && world.Town.Room &&
                    !hud.Trade(Deal.Water), "Dorm entrance / market guard");
                Check(hud.MoveLocker(1001, true) && world.Children(Gear.Stash).Contains(1001) &&
                    hud.MoveLocker(1001, false) && world.Carried(1001) && hud.MoveLocker(1001, true), "Locker round trip");
                int money = world.Credits;
                Check(hud.Trade(Deal.Sleep) && world.Day == 2 && world.Time == 420 && money - world.Credits == 12 &&
                    world.Town.Book.Any(e => e.Change == -12 && e.Text.Contains("床位与伙食")) &&
                    world.Substitute && hud.ShiftLine(1).Contains("请病假"), "Overnight settlement / next day shifts");
                people[1].Refresh(world);
                Check(people[1].Badge.text.Contains("请病假") && people[1].transform.position.x < 0, "Clinic leave");
                Debug.Log($"TinySweet PASS Dorm07B E locker store/recover day={world.Day} 07:00 fee=12 ledger={world.Town.Book.Count} substitute=True");
                yield return null;

                hud.HandleKey(Key.Tab);
                var ids = Enumerable.Range(0, 50).SelectMany(i => { hud.SetDirectoryPage(i); return hud.DirectoryIds(); }).ToArray();
                Check(hud.CurrentPage == Page.Residents && ids.SequenceEqual(Enumerable.Range(1, World.Population)),
                    "Incomplete resident directory");
                hud.SelectResident(1000);
                Check(hud.SelectedResident == 1000, "Last directory entry inaccessible");
                hud.SelectResident(6);
                Check(hud.Ask(Topic.Distant)?.SourceId == 6 && world.Journal[0].Topic == Topic.Distant, "Distant report");
                hud.SelectResident(1);
                int before = world.Journal.Count;
                Check(hud.Ask(Topic.Market)?.Text == world.Bulletin && hud.Ask(Topic.Market) != null &&
                    world.Journal.Count == before + 1 && world.Journal[0].SourceId == 1, "Market inquiry or duplicate");
                yield return null;
                hud.HandleKey(Key.Tab);
                Check(hud.CurrentPage == Page.Journal, "Missing personal journal");
                yield return null;
                hud.HandleKey(Key.Tab);
                Check(hud.CurrentPage == Page.Settlements, "Missing settlements tab");
                yield return null;
                Debug.Log("TinySweet PASS Directory residents=1000 market distant journal dedup Tab=5");

                string digest = Saves.Digest(world);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F5));
                yield return null;
                yield return null;
                Check(File.Exists(path), "F5 did not save");
                hud.HandleKey(Key.Tab);
                Check(!world.Town.Room && !hud.IsOpen && hall.AtDorm(_controller.transform.position), "Failed dorm exit");
                _runtime.AdvanceMinutes(60);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F9));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Check(Saves.Digest(_runtime.World) == digest && hud.CanUseRoom && hud.IsOpen &&
                    _runtime.World.Children(Gear.Stash).Contains(1001), "F9 failed v5 state restoration");
                _runtime.AdvanceMinutes(10);
                hud.HandleKey(Key.F5);
                File.WriteAllText(path, "{");
                hud.HandleKey(Key.F9);
                Check(hud.Message.Contains(".bak") && Saves.Digest(_runtime.World) == digest, "Backup fallback");
                File.WriteAllText(path + ".bak", "{");
                hud.HandleKey(Key.F9);
                Check(hud.Message.Contains("读取失败") && Saves.Digest(_runtime.World) == digest, "Damaged pair replaced live world");
                hud.Close();
                VerifyLedger(hud, hall);
                yield return null;
                File.WriteAllText(path, LegacyV4());
                hud.HandleKey(Key.F9);
                Check(_runtime.World.Version == 5 && _runtime.World.Seed == 19 && _runtime.World.Minutes == 420 &&
                    !_runtime.World.Town.Room && hud.SelectedItem == 0, "F9 v4 upgrade");
                hud.Close();
                Debug.Log($"TinySweet PASS Saves F5 F9 v5 .bak damagedPair v4->v5 digest={digest}");

                VerifyInquiryIsolation(hud, path);
                hud.Close();
                foreach (bool backup in new[] { false, true })
                {
                    WalkUp(hall.Entrance + Vector3.forward);
                    Check(hud.Hint().Contains("07-B"), "Dorm E prompt target");
                    hud.HandleKey(Key.E);
                    Check(hud.CanUseRoom, "Remote save setup");
                    hud.HandleKey(Key.F5);
                    if (backup)
                    {
                        hud.HandleKey(Key.F5);
                        File.WriteAllText(path, "{");
                    }
                    hud.Close();
                    Font owned = hall.Residents[0].Badge.font;
                    WalkUp(WorldMapCatalog.GetSettlement(1).WorldPosition);
                    _streamer.EvaluateStreaming();
                    float deadline = Time.realtimeSinceStartup + 30;
                    while (_streamer.IsBusy || hall != null || owned != null)
                    {
                        Check(Time.realtimeSinceStartup < deadline, "Scene or badge font leaked on unload");
                        yield return null;
                    }
                    hud.HandleKey(Key.F9);
                    _streamer.EvaluateStreaming();
                    while (!hud.CanUseRoom || !hud.IsOpen || _streamer.IsBusy)
                    {
                        Check(Time.realtimeSinceStartup < deadline, "Remote F9 restore timeout");
                        yield return null;
                    }
                    hall = ShelterInterior.Current;
                    Check(hud.CurrentPage == Page.Home && hud.Message.Contains(backup ? "已从 .bak" : "已读取"),
                        "RestoreRoom lost notification");
                    hud.Close();
                }
                Debug.Log("TinySweet PASS RemoteF9 dorm normal+backup notices retained fontReleased=True");
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = routing;
                InputSystem.settings.backgroundBehavior = focus;
                hud.SmokeSavePath = null;
                hud.Close();
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
            Check(!Directory.Exists(temp), "Gameplay save temp cleanup failed");
            Debug.Log("TinySweet PASS GameplayTemp projectTempOnly=True cleaned=True");
        }

        private static void VerifyLedger(SettlementOverviewHud hud, ShelterInterior hall)
        {
            var world = _runtime.World;
            WalkUp(hall.Market + new Vector3(-1.2f, 0, -1.4f));
            hud.HandleKey(Key.E);
            Check(hud.Trade(Deal.Wait) && world.Time == 480 && world.VegOpen &&
                hud.Trade(Deal.Greens) && hud.Trade(Deal.Water) && hud.Trade(Deal.Cook), "Substitute cooking");
            var substitute = hall.Residents.Single(p => p.Id == 4);
            substitute.Refresh(world);
            Check(substitute.transform.localPosition == ShelterResident.VegetableStand &&
                substitute.Badge.text.Contains("代守菜摊"), "Substitute missing from vegetable stand");
            Debug.Log("TinySweet PASS Shifts courierRestToWork clinicLeave substituteStand");
            hud.Close();
            WalkUp(hall.Entrance + Vector3.forward);
            hud.HandleKey(Key.E);
            int credits = world.Credits;
            Check(hud.Trade(Deal.Board) && hud.Trade(Deal.Sleep) && world.Day == 3 &&
                world.Time == 420 && credits - world.Credits == 4 && world.Town.Book[0].Change == -4, "Bed-only settlement");
            hud.Close();
            WalkUp(hall.Market + new Vector3(-1.2f, 0, -1.4f));
            hud.HandleKey(Key.E);
            var oldest = world.Town.Book.Last();
            for (int i = 0; i < 25; i++) Check(hud.Trade(Deal.Wait), "Market wait");
            hud.HandleKey(Key.Tab);
            Check(world.Town.Book.Count == 40 && !world.Town.Book.Contains(oldest) &&
                world.Town.Book[0].Balance == world.Credits, "Ledger retention");
            Debug.Log("TinySweet PASS Ledger substituteAfter08 board bedOnlyFee=4 retained=40 oldestEvicted=True");
        }

        private static string LegacyV4()
        {
            var doc = JsonNode.Parse(Saves.Encode(World.Create(19))).AsObject();
            doc["Version"] = 4;
            doc.Remove("Losses");
            foreach (var p in doc["People"].AsArray())
            {
                p.AsObject().Remove("FormerName");
                foreach (var memory in p["Memories"].AsArray())
                {
                    memory.AsObject().Remove("Event");
                    memory.AsObject().Remove("Round");
                }
            }
            return doc.ToJsonString();
        }

        private static void VerifyInquiryIsolation(SettlementOverviewHud hud, string path)
        {
            var w = _runtime.World;
            long gun = w.Worn(Gear.Holster), hat = w.Worn(Gear.Head);
            Check(w.EnterFactory() && w.Drop(gun) && w.Drop(hat) && w.ReturnHome(), "Loss fixture");
            _runtime.AdvanceMinutes(720);
            Check(w.Root(gun) == Gear.Shop && w.Root(hat) == Gear.Shop, "Two unseen sales expected");
            Saves.Save(w, path);
            var target = ShelterInterior.Current.Residents.Single(r => r.Id == 3);
            target.Refresh(w);
            WalkUp(target.transform.position + target.transform.forward * .6f);
            hud.HandleKey(Key.E);
            Check(hud.SelectedResident == 3 && hud.CurrentPage == Page.Residents, "Lost property E target");
            hud.SelectItem(hat);
            hud.SelectResident(1);
            Check(hud.SelectedItem == 0 && hud.Ask(Topic.Lost) == null && hud.Message == "", "Lost selection leaked on switch");
            hud.SelectResident(3);
            foreach (long invalid in new long[] { 0, -1, 1001, long.MaxValue })
            {
                hud.SelectItem(invalid);
                Check(hud.SelectedItem == 0 && hud.Ask(Topic.Lost) == null && hud.InquiryLabel(invalid) == "",
                    "Wildcard, carried or invalid lost item accepted");
            }
            Check(hud.Ask(Topic.Market) != null && w.Journal.All(n => n.ItemId == 0 && !n.Text.Contains("旧货商")) &&
                w.RedemptionPrice(gun) == null && w.RedemptionPrice(hat) == null &&
                hud.InquiryLabel(gun) == $"#{gun}   手枪" && hud.InquiryLabel(hat) == $"#{hat}   安全帽",
                "Unasked custody or price leaked");
            hud.SelectItem(gun);
            Check(hud.Ask(Topic.Lost)?.ItemId == gun && w.Journal[0].ItemId == gun && w.RedemptionPrice(gun) != null &&
                w.RedemptionPrice(hat) == null && w.Journal.All(n => n.ItemId != hat), "Lost inquiry was not item specific");
            hud.HandleKey(Key.F9);
            Check(hud.SelectedItem == 0 && !hud.Message.Contains("旧货商") && _runtime.World.Journal.Count == 0 &&
                _runtime.World.RedemptionPrice(gun) == null, "Stale inquiry after F9");
            Debug.Log("TinySweet PASS Isolation CanInquire explicit itemId invalid=4 twoUnseenSales=True journalAndQuoteScoped=True F9Reset=True");
        }
    }
}
