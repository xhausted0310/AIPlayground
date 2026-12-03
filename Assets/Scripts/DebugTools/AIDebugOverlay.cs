using System.Text;
using AIPlayground.Enemy;
using AIPlayground.Gameplay;
using UnityEngine;

namespace AIPlayground.DebugTools
{
    /// <summary>
    /// IMGUI overlay: player HUD, a label with the current decision above every enemy and,
    /// with F1, the full utility breakdown (every action score and its considerations).
    /// </summary>
    public class AIDebugOverlay : MonoBehaviour
    {
        [SerializeField] private bool showScores = true;
        [SerializeField] private PlayerController player;

        private readonly StringBuilder _builder = new();
        private GUIStyle _labelStyle;
        private GUIStyle _boxStyle;
        private Camera _camera;

        private void Awake()
        {
            _camera = Camera.main;
            if (player == null)
                player = FindFirstObjectByType<PlayerController>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1))
                showScores = !showScores;
        }

        private void OnGUI()
        {
            EnsureStyles();
            DrawHud();

            if (_camera == null)
                _camera = Camera.main;
            if (_camera == null)
                return;

            foreach (var enemy in EnemyAI.Instances)
                DrawEnemyLabel(enemy);
        }

        private void DrawHud()
        {
            _builder.Clear();
            if (player != null)
            {
                _builder.Append(player.Health.IsDead
                    ? "YOU ARE DEAD - respawning..."
                    : $"HP {player.Health.Current:0}/{player.Health.Max:0}   Ammo {player.Weapon.Ammo}/{player.Weapon.MagazineSize}{(player.Weapon.IsReloading ? " (reloading)" : "")}");
                _builder.AppendLine();
            }

            _builder.Append("WASD move | Mouse aim | LMB shoot | R reload | F1 toggle AI scores");
            _builder.AppendLine();
            _builder.Append("Green patrol | Yellow investigate | Orange chase | Red attack | Blue cover");
            GUI.Box(new Rect(10, 10, 560, 64), _builder.ToString(), _boxStyle);
        }

        private void DrawEnemyLabel(EnemyAI enemy)
        {
            var screen = _camera.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.4f);
            if (screen.z < 0f)
                return;

            _builder.Clear();
            _builder.Append($"<b>{enemy.Status}</b>  HP {enemy.Health.Current:0}  Ammo {enemy.Weapon.Ammo}");

            if (showScores && !enemy.Health.IsDead)
            {
                foreach (var action in enemy.Brain.Reasoner.Actions)
                {
                    _builder.AppendLine();
                    var marker = action == enemy.Brain.LastAction ? "> " : "   ";
                    _builder.Append($"{marker}{action.Name}: {action.LastScore:0.00}  ");
                    foreach (var c in action.Considerations)
                        _builder.Append($"[{c.Name} {c.LastScore:0.0}] ");
                }
            }

            var content = new GUIContent(_builder.ToString());
            var size = _labelStyle.CalcSize(content);
            var rect = new Rect(screen.x - size.x * 0.5f, Screen.height - screen.y - size.y, size.x, size.y);
            GUI.Box(rect, content, _labelStyle);
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null)
                return;

            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.6f));
            background.Apply();

            _labelStyle = new GUIStyle(GUI.skin.box)
            {
                richText = true,
                alignment = TextAnchor.UpperLeft,
                fontSize = 11,
                normal = { background = background, textColor = Color.white },
                padding = new RectOffset(6, 6, 4, 4)
            };

            _boxStyle = new GUIStyle(_labelStyle) { fontSize = 13 };
        }
    }
}
