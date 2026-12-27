using System;
using TinySweet.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace TinySweet.UnityGame
{
    public sealed class SettlementOverviewHud : MonoBehaviour
    {
        [SerializeField] private SocietyRuntime runtime;
        [SerializeField] private ThirdPersonController playerController;
        [SerializeField] private bool showAllSettlements = true;

        private Font _uiFont;
        private bool _ownsUiFont;
        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _activeButtonStyle;
        private Vector2 _listScroll;
        private bool _stylesReady;

        public bool HasOwnedDynamicFont => _ownsUiFont && _uiFont != null;

        public void Configure(SocietyRuntime societyRuntime, ThirdPersonController controller = null)
        {
            runtime = societyRuntime;
            playerController = controller;
        }

        private void Start()
        {
            if (runtime == null)
            {
                runtime = SocietyRuntime.Current != null
                    ? SocietyRuntime.Current
                    : FindFirstObjectByType<SocietyRuntime>();
            }

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<ThirdPersonController>();
            }
        }

        private void OnDestroy()
        {
            if (_ownsUiFont && _uiFont != null)
            {
                Destroy(_uiFont);
            }

            _uiFont = null;
            _ownsUiFont = false;
            _stylesReady = false;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || runtime == null)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                showAllSettlements = !showAllSettlements;
            }

            if (keyboard.tKey.wasPressedThisFrame)
            {
                bool bigStep = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                runtime.AdvanceMinutes(bigStep ? 60 : 10);
            }
        }

        private void OnGUI()
        {
            if (runtime == null || runtime.World == null)
            {
                return;
            }

            EnsureStyles();

            var world = runtime.World;
            var active = runtime.GetActiveSummary();
            string pipelineName = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.name
                : "Built-in (None)";
            string streamStatus = runtime.Streamer != null
                ? runtime.Streamer.GetLoadedSummaryText()
                : "未挂载流式器";
            string stance = playerController == null
                ? "未知"
                : playerController.IsCrouching
                    ? "潜行"
                    : playerController.IsSprinting
                        ? "奔跑"
                        : "步行/站立";

            // Top summary bar
            GUILayout.BeginArea(new Rect(14, 12, Screen.width - 28, 70), _boxStyle);
            string timeText = $"第 {world.Day} 天 {world.Time / 60:00}:{world.Time % 60:00}";
            string nearbyText = runtime.NearbySettlementIndex >= 0 && active != null
                ? $"当前区域: [{active.Index:00}] {active.Name} ({active.ResidentCount}人)"
                : active != null
                    ? $"已选聚落: [{active.Index:00}] {active.Name} ({active.ResidentCount}人)"
                    : "荒原巡行中";
            GUILayout.Label(
                $"TinySweet v0.6 (Unity 6 URP 废土)  |  {timeText}  |  总人口: {world.People.Length}  |  姿态: {stance}  |  流式场景: {streamStatus}  |  {nearbyText}",
                _headerStyle);
            GUILayout.Label(
                $"管线: {pipelineName}  |  WASD 移动 · Shift 奔跑 · C/Ctrl 潜行 · 右键/QE 旋转视角 · 滚轮 缩放 · Tab 12聚落 · T/Shift+T 推进时间",
                _bodyStyle);
            GUILayout.EndArea();

            // Left panel: All 12 settlements overview
            if (showAllSettlements && runtime.Summaries != null && runtime.Summaries.Length > 0)
            {
                float panelHeight = Mathf.Min(Screen.height - 108, 490);
                GUILayout.BeginArea(new Rect(14, 92, 470, panelHeight), _boxStyle);
                GUILayout.Label($"全部 12 聚落坐标与概览 (共 {world.People.Length} 名居民，点击可切换查看)", _headerStyle);
                _listScroll = GUILayout.BeginScrollView(_listScroll, false, false);

                for (int i = 0; i < runtime.Summaries.Length; i++)
                {
                    var s = runtime.Summaries[i];
                    bool isNearby = i == runtime.NearbySettlementIndex;
                    bool isSelected = i == runtime.SelectedSettlementIndex;
                    bool isLoaded = runtime.Streamer != null && runtime.Streamer.IsSettlementLoaded(i);
                    string prefix = isNearby ? "★" : isSelected ? "▶" : "  ";
                    string loadedTag = isLoaded ? "[已加载]" : "";
                    string label = $"{prefix} [{s.Index:00}] {s.Name}{loadedTag} ({s.ResidentCount,3}人) · {s.RegionTag}";
                    if (GUILayout.Button(label, (isNearby || isSelected) ? _activeButtonStyle : _buttonStyle))
                    {
                        runtime.SelectSettlement(i);
                    }
                }

                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }

            // Right panel: Active / nearby settlement live Core details
            if (active != null)
            {
                float rightWidth = 370;
                float rightX = Mathf.Max(494, Screen.width - rightWidth - 14);
                float rightHeight = Mathf.Min(Screen.height - 108, 430);
                GUILayout.BeginArea(new Rect(rightX, 92, rightWidth, rightHeight), _boxStyle);
                string badge = runtime.NearbySettlementIndex == active.Index ? "【当前所在】" : "【当前选中】";
                GUILayout.Label($"{badge} [{active.Index:00}] {active.Name} ({active.RegionTag})", _headerStyle);
                GUILayout.Label($"世界坐标: ({active.WorldPosition.x:0}, {active.WorldPosition.z:0})m  |  居民: {active.ResidentCount} / {world.People.Length}", _bodyStyle);
                GUILayout.Label($"街区: {active.Districts}", _bodyStyle);
                GUILayout.Label(
                    $"当前活动: 工作 {active.Working} · 市集 {active.Market} · 进餐 {active.Eating} · 休息 {active.Resting} · 睡眠 {active.Sleeping}",
                    _bodyStyle);
                GUILayout.Space(6);
                GUILayout.Label("代表居民 (Core 实时档案):", _headerStyle);

                for (int i = 0; i < active.SampleResidents.Count; i++)
                {
                    var r = active.SampleResidents[i];
                    GUILayout.Label($"#{r.Id} {r.Name} · {r.District} · {r.Occupation} · {r.State}", _bodyStyle);
                }

                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+10 分钟", _buttonStyle))
                {
                    runtime.AdvanceMinutes(10);
                }
                if (GUILayout.Button("+60 分钟", _buttonStyle))
                {
                    runtime.AdvanceMinutes(60);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            try
            {
                _uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian", "Arial Unicode MS" },
                    14);
                _ownsUiFont = _uiFont != null;
            }
            catch (Exception)
            {
                _uiFont = null;
                _ownsUiFont = false;
            }

            Font font = _uiFont != null ? _uiFont : GUI.skin.font;

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _headerStyle.normal.textColor = new Color(0.92f, 0.91f, 0.88f, 1f);

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 13,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.80f, 0.82f, 0.80f, 1f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 5, 5)
            };

            _activeButtonStyle = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold
            };
            _activeButtonStyle.normal.textColor = new Color(0.92f, 0.76f, 0.42f, 1f);

            _stylesReady = true;
        }
    }
}
