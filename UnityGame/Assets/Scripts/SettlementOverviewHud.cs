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
        [SerializeField] private bool showAllSettlements = true;

        private Font _uiFont;
        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _activeButtonStyle;
        private Vector2 _listScroll;
        private bool _stylesReady;

        public void Configure(SocietyRuntime societyRuntime)
        {
            runtime = societyRuntime;
        }

        private void Start()
        {
            if (runtime == null)
            {
                runtime = SocietyRuntime.Current != null
                    ? SocietyRuntime.Current
                    : FindFirstObjectByType<SocietyRuntime>();
            }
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

            // Top summary bar
            GUILayout.BeginArea(new Rect(14, 12, Screen.width - 28, 66), _boxStyle);
            string timeText = $"第 {world.Day} 天 {world.Time / 60:00}:{world.Time % 60:00}";
            string nearbyText = runtime.NearbySettlementIndex >= 0 && active != null
                ? $"附近聚落: [{active.Index:00}] {active.Name} ({active.ResidentCount}人, {runtime.NearestMarkerDistance:0.0}m)"
                : active != null
                    ? $"已选聚落: [{active.Index:00}] {active.Name} ({active.ResidentCount}人) | 靠近光柱自动高亮"
                    : "靠近任意聚落光柱查看详情";
            GUILayout.Label(
                $"TinySweet v0.5 (Unity 6 URP 3D)  |  {timeText}  |  总人口: {world.People.Length}  |  管线: {pipelineName}  |  {nearbyText}",
                _headerStyle);
            GUILayout.Label(
                "操作: WASD/方向键 移动  |  Shift 冲刺  |  鼠标右键拖拽 或 Q/E 旋转视角  |  滚轮 缩放  |  Tab 展开/收起12聚落  |  T 推进10分钟 (Shift+T +60分钟)",
                _bodyStyle);
            GUILayout.EndArea();

            // Left panel: All 12 settlements overview
            if (showAllSettlements && runtime.Summaries != null && runtime.Summaries.Length > 0)
            {
                float panelHeight = Mathf.Min(Screen.height - 104, 490);
                GUILayout.BeginArea(new Rect(14, 88, 455, panelHeight), _boxStyle);
                GUILayout.Label($"全部 12 聚落概览 (共 {world.People.Length} 名居民，点击可切换查看)", _headerStyle);
                _listScroll = GUILayout.BeginScrollView(_listScroll, false, false);

                for (int i = 0; i < runtime.Summaries.Length; i++)
                {
                    var s = runtime.Summaries[i];
                    bool isNearby = i == runtime.NearbySettlementIndex;
                    bool isSelected = i == runtime.SelectedSettlementIndex;
                    string prefix = isNearby ? "★" : isSelected ? "▶" : "  ";
                    string label = $"{prefix} [{s.Index:00}] {s.Name}  ({s.ResidentCount,3}人)  |  {s.SampleSummary}";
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
                float rightX = Mathf.Max(480, Screen.width - rightWidth - 14);
                float rightHeight = Mathf.Min(Screen.height - 104, 420);
                GUILayout.BeginArea(new Rect(rightX, 88, rightWidth, rightHeight), _boxStyle);
                string badge = runtime.NearbySettlementIndex == active.Index ? "【当前附近】" : "【当前选中】";
                GUILayout.Label($"{badge} [{active.Index:00}] {active.Name}", _headerStyle);
                GUILayout.Label($"居民人数: {active.ResidentCount} / {world.People.Length}", _bodyStyle);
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
            }
            catch (Exception)
            {
                _uiFont = null;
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
            _headerStyle.normal.textColor = new Color(0.95f, 0.97f, 1f, 1f);

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 13,
                wordWrap = true
            };
            _bodyStyle.normal.textColor = new Color(0.86f, 0.91f, 0.96f, 1f);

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
            _activeButtonStyle.normal.textColor = new Color(1f, 0.92f, 0.45f, 1f);

            _stylesReady = true;
        }
    }
}
