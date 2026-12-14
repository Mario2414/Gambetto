using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Gambetto.Scripts.Community
{
    /// <summary>
    /// The level maker: paint a single-room level on a 2D map or on the real 3D board, test it in
    /// the game, and publish it once beaten. Builds its whole interface from code.
    /// </summary>
    public class LevelEditor : MonoBehaviour
    {
        private class Tool
        {
            public string Label;
            public string Symbol;
            public string Sprite; // icon, or null for a plain swatch
            public string Group;
        }

        private static readonly Tool[] Tools =
        {
            new() { Group = "Board", Label = "Floor", Symbol = LevelData.Floor },
            new() { Group = "Board", Label = "Pit", Symbol = LevelData.Pit },
            new() { Group = "Board", Label = "Your start", Symbol = LevelData.Start, Sprite = "wP" },
            new() { Group = "Board", Label = "Exit", Symbol = LevelData.Exit, Sprite = "wK" },
            new() { Group = "Enemies", Label = "Enemy pawn", Symbol = "P", Sprite = "wP" },
            new() { Group = "Enemies", Label = "Enemy knight", Symbol = "KN", Sprite = "wN" },
            new() { Group = "Enemies", Label = "Enemy bishop", Symbol = "B", Sprite = "wB" },
            new() { Group = "Enemies", Label = "Enemy rook", Symbol = "R", Sprite = "wR" },
            new() { Group = "Enemies", Label = "Enemy queen", Symbol = "Q", Sprite = "wQ" },
            new() { Group = "Power-ups", Label = "Become a knight", Symbol = "PK", Sprite = "wN" },
            new() { Group = "Power-ups", Label = "Become a bishop", Symbol = "PB", Sprite = "wB" },
            new() { Group = "Power-ups", Label = "Become a rook", Symbol = "PR", Sprite = "wR" },
            new() { Group = "Power-ups", Label = "Become a pawn", Symbol = "PP", Sprite = "wP" },
            new() { Group = "Items", Label = "Key", Symbol = LevelData.Key, Sprite = "keyGambettoo" },
            new() { Group = "Items", Label = "Door (opens with the key)", Symbol = LevelData.Door },
            new() { Group = "Items", Label = "Bomb", Symbol = LevelData.Bomb, Sprite = "gambettoBomb" },
        };

        // Kept across scene loads, so a test play comes back to the same board and history
        private static LevelData _draft;
        private static readonly List<LevelData> UndoStack = new();
        private static readonly List<LevelData> RedoStack = new();
        private static int _toolIndex = 1;
        private static bool _sleepers;
        private static bool _show3D = true;
        private static bool _returningFromTest;
        private static float _yaw = 45f;
        private const int MaxUndo = 100;

        private static string DraftPath =>
            Path.Combine(Application.persistentDataPath, "LevelMaker", "draft.json");

        // 3D
        private Camera _camera;
        private Material _lightMaterial;
        private Material _darkMaterial;
        private Material _doorMaterial;
        private GameObject _cubePrefab;
        private Transform _board3D;
        private GameObject[] _cellObjects = Array.Empty<GameObject>();
        private string[] _shown = Array.Empty<string>();
        private GameObject _hover;
        private float _zoom;
        private Vector3 _lastMouse;

        // 2D: fixed colors close to how the lit 3D board looks (the raw material colors are much
        // darker, and the dark squares would look like pits)
        private readonly Color _lightColor = new(0.86f, 0.85f, 0.96f);
        private readonly Color _darkColor = new(0.55f, 0.54f, 0.83f);
        private readonly Color _pitColor = new(0.03f, 0.04f, 0.13f, 0.95f);
        private readonly Color _enemyTint = new(0.11f, 0.12f, 0.33f);
        private RectTransform _board2D;
        private Image[] _cellImages = Array.Empty<Image>();
        private Image[] _cellIcons = Array.Empty<Image>();
        private TextMeshProUGUI[] _cellTags = Array.Empty<TextMeshProUGUI>();
        private float _cellSize;

        // UI
        private Canvas _canvas;
        private readonly List<Image> _toolTiles = new();
        private TextMeshProUGUI _toolName;
        private Button _wakeNow;
        private Button _wakeNear;
        private Button _view2D;
        private Button _view3D;
        private Button _publishButton;
        private TMP_InputField _nameInput;
        private TMP_InputField _authorInput;
        private TextMeshProUGUI _widthLabel;
        private TextMeshProUGUI _heightLabel;
        private readonly List<(Image dot, TextMeshProUGUI label)> _checks = new();
        private TextMeshProUGUI _status;
        private TextMeshProUGUI _hint;
        private GameObject _publishedPanel;
        private TextMeshProUGUI _publishedCode;

        // painting
        private bool _painting;
        private bool _strokeChanged;
        private int _lastPainted = -1;
        private bool _publishing;

        private Tool CurrentTool => Tools[_toolIndex];

        private void Start()
        {
            Time.timeScale = 1f;
            _camera = Camera.main;
            var scheme = FindAnyObjectByType<ColorScheme>();
            if (scheme != null)
            {
                _lightMaterial = scheme.lightMaterial;
                _darkMaterial = scheme.darkMaterial;
            }
            _doorMaterial = new Material(_lightMaterial);
            _doorMaterial.color = UiKit.Accent;
            _cubePrefab = Resources.Load<GameObject>("Prefabs/ChessBoardCube 1");

            if (_draft == null)
                _draft = LoadDraft() ?? LevelData.CreateEmpty();
            if (string.IsNullOrEmpty(_draft.author))
                _draft.author = PlayerPrefs.GetString("LevelMakerAuthor", "");

            _board3D = new GameObject("Board 3D").transform;
            _hover = Instantiate(Resources.Load<GameObject>("Prefabs/Square"));
            _hover.name = "Hover";
            _hover.SetActive(false);

            BuildUi();
            RebuildBoard();
            ApplyView();
            SelectTool(_toolIndex);
            RefreshPanel();

            if (_returningFromTest)
            {
                _returningFromTest = false;
                if (CustomLevelSession.WasBeaten(_draft))
                    SetStatus("You beat your level. It's ready to publish.", UiKit.Good);
                else
                    SetStatus("Not beaten yet. Reach the exit in a test to unlock Publish.", UiKit.Muted);
            }
            else
            {
                SetStatus("Paint the board, then press Test to play it.", UiKit.Muted);
            }
        }

        #region Input

        private void Update()
        {
            if (_publishedPanel != null && _publishedPanel.activeSelf)
                return;
            HandleKeys();
            var cell = CellUnderMouse();
            UpdateHover(cell);
            HandleMouse(cell);
        }

        private bool TypingInField()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
                return false;
            var field = selected.GetComponent<TMP_InputField>();
            return field != null && field.isFocused;
        }

        private void HandleKeys()
        {
            if (TypingInField())
                return;
            var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.Z))
                Undo();
            else if (ctrl && Input.GetKeyDown(KeyCode.Y))
                Redo();
            else if (Input.GetKeyDown(KeyCode.Tab))
                SetView(!_show3D);
            else if (Input.GetKeyDown(KeyCode.T))
                Test();
            else if (_show3D && Input.GetKeyDown(KeyCode.Q))
                _yaw -= 90f;
            else if (_show3D && Input.GetKeyDown(KeyCode.E))
                _yaw += 90f;

            for (var i = 0; i < 9 && i < Tools.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                    SelectTool(i);
        }

        private void HandleMouse(Vector2Int? cell)
        {
            var overUi = UiKit.PointerOverUi();

            if (_show3D)
            {
                // right-drag turns the board, the wheel zooms
                if (Input.GetMouseButton(1))
                    _yaw += (Input.mousePosition.x - _lastMouse.x) * 0.3f;
                if (!overUi && Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
                    _zoom = Mathf.Clamp(_zoom - Input.mouseScrollDelta.y * 0.6f, 2.5f, 14f);
                PlaceCamera();
            }
            _lastMouse = Input.mousePosition;

            var paintButton = Input.GetMouseButton(0) ? 0 : (!_show3D && Input.GetMouseButton(1) ? 1 : -1);
            if (!_painting && paintButton >= 0 && Input.GetMouseButtonDown(paintButton) && !overUi && cell.HasValue)
            {
                _painting = true;
                _strokeChanged = false;
                _lastPainted = -1;
                PushUndo();
            }

            if (_painting && paintButton >= 0 && cell.HasValue)
            {
                var index = cell.Value.y * _draft.width + cell.Value.x;
                if (index != _lastPainted)
                {
                    _lastPainted = index;
                    Paint(cell.Value.y, cell.Value.x, paintButton == 1 ? LevelData.Floor : SymbolToPlace());
                }
            }

            if (_painting && paintButton < 0)
            {
                _painting = false;
                if (_strokeChanged)
                    OnBoardChanged();
                else
                    UndoStack.RemoveAt(UndoStack.Count - 1); // nothing changed: forget the snapshot
            }
        }

        private string SymbolToPlace()
        {
            var symbol = CurrentTool.Symbol;
            if (LevelData.IsEnemy(symbol))
                symbol += _sleepers ? LevelData.Sleeper : LevelData.Hunter;
            return symbol;
        }

        private void Paint(int row, int column, string symbol)
        {
            if (_draft.Get(row, column) == symbol)
                return;
            _draft.Set(row, column, symbol);
            _strokeChanged = true;
            RefreshCells();
        }

        /// <summary>The board cell under the mouse as (column, row), or null.</summary>
        private Vector2Int? CellUnderMouse()
        {
            if (_show3D)
            {
                if (_camera == null)
                    return null;
                var ray = _camera.ScreenPointToRay(Input.mousePosition);
                var plane = new Plane(Vector3.up, Vector3.zero);
                if (!plane.Raycast(ray, out var distance))
                    return null;
                var p = ray.GetPoint(distance);
                var row = _draft.height - Mathf.RoundToInt(p.x);
                var column = _draft.width - Mathf.RoundToInt(p.z);
                return _draft.InBounds(row, column) ? new Vector2Int(column, row) : null;
            }

            if (_board2D == null)
                return null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_board2D, Input.mousePosition, null, out var local);
            var size = _board2D.rect.size;
            var c = Mathf.FloorToInt((local.x + size.x / 2) / _cellSize);
            var r = Mathf.FloorToInt((size.y / 2 - local.y) / _cellSize);
            return _draft.InBounds(r, c) ? new Vector2Int(c, r) : null;
        }

        private void UpdateHover(Vector2Int? cell)
        {
            var show = _show3D && cell.HasValue && !UiKit.PointerOverUi();
            _hover.SetActive(show);
            if (show)
                _hover.transform.position = WorldPosition(cell.Value.y, cell.Value.x) + new Vector3(0, 0.002f, 0);
        }

        #endregion

        #region Editing

        private void PushUndo()
        {
            UndoStack.Add(_draft.Clone());
            if (UndoStack.Count > MaxUndo)
                UndoStack.RemoveAt(0);
            RedoStack.Clear();
        }

        private void Undo()
        {
            if (UndoStack.Count == 0)
                return;
            RedoStack.Add(_draft.Clone());
            Restore(UndoStack[^1]);
            UndoStack.RemoveAt(UndoStack.Count - 1);
        }

        private void Redo()
        {
            if (RedoStack.Count == 0)
                return;
            UndoStack.Add(_draft.Clone());
            Restore(RedoStack[^1]);
            RedoStack.RemoveAt(RedoStack.Count - 1);
        }

        private void Restore(LevelData snapshot)
        {
            // undo covers the board, not the name and author being typed
            var name = _draft.name;
            var author = _draft.author;
            var sizeChanged = snapshot.width != _draft.width || snapshot.height != _draft.height;
            _draft = snapshot.Clone();
            _draft.name = name;
            _draft.author = author;
            if (sizeChanged)
                RebuildBoard();
            else
                RefreshCells();
            OnBoardChanged();
        }

        private void NewLevel()
        {
            PushUndo();
            var fresh = LevelData.CreateEmpty(_draft.width, _draft.height);
            fresh.author = _draft.author;
            _draft = fresh;
            _nameInput.SetTextWithoutNotify("");
            RefreshCells();
            OnBoardChanged();
            SetStatus("New board. Undo brings the old one back.", UiKit.Muted);
        }

        private void Resize(int dWidth, int dHeight)
        {
            var width = Mathf.Clamp(_draft.width + dWidth, LevelData.MinSize, LevelData.MaxSize);
            var height = Mathf.Clamp(_draft.height + dHeight, LevelData.MinSize, LevelData.MaxSize);
            if (width == _draft.width && height == _draft.height)
                return;
            PushUndo();
            _draft.Resize(width, height);
            RebuildBoard();
            OnBoardChanged();
        }

        private void OnBoardChanged()
        {
            SaveDraft();
            RefreshPanel();
        }

        private void SelectTool(int index)
        {
            _toolIndex = index;
            for (var i = 0; i < _toolTiles.Count; i++)
            {
                _toolTiles[i].color = i == index ? UiKit.Selected : UiKit.ButtonColor;
                var outline = _toolTiles[i].GetComponent<Outline>();
                outline.enabled = i == index;
            }
            if (_toolName != null)
                _toolName.text = "Painting: " + CurrentTool.Label;
        }

        private void SetSleepers(bool sleepers)
        {
            _sleepers = sleepers;
            _wakeNow.SetFill(sleepers ? UiKit.ButtonColor : UiKit.Accent);
            _wakeNear.SetFill(sleepers ? UiKit.Accent : UiKit.ButtonColor);
        }

        private void SetView(bool show3D)
        {
            _show3D = show3D;
            ApplyView();
        }

        private void ApplyView()
        {
            _board3D.gameObject.SetActive(_show3D);
            _board2D.gameObject.SetActive(!_show3D);
            _view3D.SetFill(_show3D ? UiKit.Accent : UiKit.ButtonColor);
            _view2D.SetFill(_show3D ? UiKit.ButtonColor : UiKit.Accent);
            _hint.text = _show3D
                ? "Left-click to paint   ·   Right-drag to turn the board   ·   Scroll to zoom   ·   Tab for 2D   ·   T to test"
                : "Left-click to paint   ·   Right-click to clear   ·   Tab for 3D   ·   T to test   ·   Ctrl+Z to undo";
        }

        private void Test()
        {
            if (!_draft.Validate(out var error))
            {
                SetStatus(error, UiKit.Bad);
                return;
            }
            SaveDraft();
            _returningFromTest = true;
            CustomLevelSession.StartTest(_draft);
        }

        private void Publish()
        {
            if (_publishing)
                return;
            _draft.name = _nameInput.text.Trim();
            _draft.author = _authorInput.text.Trim();
            if (!_draft.Validate(out var error))
                SetStatus(error, UiKit.Bad);
            else if (!CustomLevelSession.WasBeaten(_draft))
                SetStatus("Beat your level in a test first, so every published level can be finished.", UiKit.Bad);
            else if (_draft.name.Length == 0)
                SetStatus("Give your level a name.", UiKit.Bad);
            else if (_draft.author.Length == 0)
                SetStatus("Add your name as the author.", UiKit.Bad);
            else
            {
                _publishing = true;
                SetStatus("Publishing…", UiKit.Muted);
                PlayerPrefs.SetString("LevelMakerAuthor", _draft.author);
                CommunityApi.Instance.Publish(
                    _draft,
                    code =>
                    {
                        _publishing = false;
                        _draft.code = code;
                        SaveDraft();
                        SetStatus("Published with code " + code + ".", UiKit.Good);
                        ShowPublished(code);
                    },
                    message =>
                    {
                        _publishing = false;
                        SetStatus(message, UiKit.Bad);
                    }
                );
            }
        }

        private void BackToMenu()
        {
            SaveDraft();
            CustomLevelSession.LoadScene("MainMenu");
        }

        private static LevelData LoadDraft()
        {
            try
            {
                if (!File.Exists(DraftPath))
                    return null;
                var level = JsonUtility.FromJson<LevelData>(File.ReadAllText(DraftPath));
                if (level == null || level.cells == null || level.cells.Count != level.width * level.height)
                    return null;
                // a hand-edited or old draft with something the game can't load starts over
                return level.cells.TrueForAll(LevelData.IsKnownSymbol) ? level : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Level maker: couldn't read the saved draft: " + e.Message);
                return null;
            }
        }

        private void SaveDraft()
        {
            try
            {
                if (_nameInput != null)
                    _draft.name = _nameInput.text.Trim();
                if (_authorInput != null)
                    _draft.author = _authorInput.text.Trim();
                Directory.CreateDirectory(Path.GetDirectoryName(DraftPath)!);
                File.WriteAllText(DraftPath, JsonUtility.ToJson(_draft));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Level maker: couldn't save the draft: " + e.Message);
            }
        }

        #endregion

        #region Board

        /// <summary>Where a cell sits in the world: the same place the game puts it.</summary>
        private Vector3 WorldPosition(int row, int column) =>
            new(_draft.height - row, 0f, _draft.width - column);

        private void RebuildBoard()
        {
            foreach (Transform child in _board3D)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _cellObjects = new GameObject[_draft.cells.Count];
            _shown = new string[_draft.cells.Count];
            _zoom = Mathf.Max(_draft.width, _draft.height) * 0.6f + 1f;
            Build2DGrid();
            RefreshCells();
            PlaceCamera();
        }

        private void PlaceCamera()
        {
            if (_camera == null)
                return;
            var center = new Vector3((_draft.height + 1) / 2f, 0f, (_draft.width + 1) / 2f);
            var rotation = Quaternion.Euler(45f, _yaw, 0f);
            _camera.orthographic = true;
            _camera.orthographicSize = _zoom;
            _camera.transform.rotation = rotation;
            // nudge the board right a little: the tool palette covers more of the left side
            _camera.transform.position = center - rotation * Vector3.forward * 60f - _camera.transform.right * (_zoom * 0.12f);
        }

        /// <summary>Updates every cell whose symbol changed since it was last drawn.</summary>
        private void RefreshCells()
        {
            for (var i = 0; i < _draft.cells.Count; i++)
            {
                var symbol = _draft.cells[i];
                if (_shown[i] == symbol)
                    continue;
                _shown[i] = symbol;
                var row = i / _draft.width;
                var column = i % _draft.width;
                Draw2DCell(i, row, column, symbol);
                Draw3DCell(i, row, column, symbol);
            }
        }

        private void Draw3DCell(int index, int row, int column, string symbol)
        {
            if (_cellObjects[index] != null)
            {
                _cellObjects[index].SetActive(false); // Destroy only happens at the end of the frame
                Destroy(_cellObjects[index]);
            }
            _cellObjects[index] = null;
            if (symbol == LevelData.Pit)
                return;

            var position = WorldPosition(row, column);
            var root = new GameObject($"Cell {row},{column}").transform;
            root.SetParent(_board3D, false);
            root.localPosition = position;
            _cellObjects[index] = root.gameObject;

            var cube = Instantiate(_cubePrefab, root);
            cube.transform.localPosition = new Vector3(0, _cubePrefab.transform.position.y, 0);
            cube.GetComponent<MeshRenderer>().sharedMaterial =
                symbol == LevelData.Door ? _doorMaterial
                : ((int)position.x + (int)position.z) % 2 == 0 ? _lightMaterial
                : _darkMaterial;

            var kind = LevelData.EnemyKind(symbol);
            switch (symbol)
            {
                case LevelData.Start:
                    AddPiece("Pawn", root, _lightMaterial, false);
                    break;
                case LevelData.Exit:
                    AddTile("EndLevelNew", root);
                    break;
                case LevelData.Key:
                    AddTile("Key", root);
                    break;
                case LevelData.Bomb:
                    AddTile("Bomb", root);
                    break;
                case "PK":
                    AddTile("KnightPowerUp", root);
                    break;
                case "PB":
                    AddTile("BishopPowerUp", root);
                    break;
                case "PR":
                    AddTile("RookPowerUp", root);
                    break;
                case "PP":
                    AddTile("PawnPowerUp", root);
                    break;
                default:
                    if (LevelData.IsEnemy(symbol))
                        AddPiece(PieceName(kind), root, _darkMaterial, LevelData.IsSleeper(symbol));
                    break;
            }
        }

        private static string PieceName(string kind) =>
            kind switch
            {
                "P" => "Pawn",
                "KN" => "Knight",
                "B" => "Bishop",
                "R" => "Rook",
                _ => "Queen"
            };

        /// <summary>
        /// Adds a piece's model only: the prefab is instantiated under an inactive parent so its
        /// game scripts never wake up, then stripped of everything but what draws it.
        /// </summary>
        private static void AddPiece(string prefabName, Transform parent, Material material, bool sleeping)
        {
            var holder = new GameObject("holder");
            holder.SetActive(false);
            var piece = Instantiate(Resources.Load<GameObject>("Prefabs/Pieces/" + prefabName), holder.transform);
            foreach (var script in piece.GetComponents<GameCore.Piece.Piece>())
                DestroyImmediate(script);
            foreach (var collider in piece.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(collider);
            foreach (var body in piece.GetComponentsInChildren<Rigidbody>(true))
                DestroyImmediate(body);
            var bubble = piece.transform.Find("SleepBubble");
            if (bubble != null && !sleeping)
                DestroyImmediate(bubble.gameObject);
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = Vector3.zero;
            Destroy(holder);
        }

        private static void AddTile(string prefabName, Transform parent)
        {
            var tile = Instantiate(Resources.Load<GameObject>("Prefabs/TilePrefabs/" + prefabName), parent);
            tile.transform.localPosition = new Vector3(0, 0.001f, 0);
        }

        private void Build2DGrid()
        {
            foreach (Transform child in _board2D)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _cellSize = Mathf.Floor(Mathf.Min(980f / _draft.width, 700f / _draft.height, 70f));
            _board2D.sizeDelta = new Vector2(_cellSize * _draft.width, _cellSize * _draft.height);

            var count = _draft.cells.Count;
            _cellImages = new Image[count];
            _cellIcons = new Image[count];
            _cellTags = new TextMeshProUGUI[count];
            for (var i = 0; i < count; i++)
            {
                var row = i / _draft.width;
                var column = i % _draft.width;
                var cell = UiKit.Rect($"Cell {row},{column}", _board2D).gameObject.AddComponent<Image>();
                cell.raycastTarget = false;
                cell.rectTransform.anchorMin = cell.rectTransform.anchorMax = cell.rectTransform.pivot = new Vector2(0, 1);
                cell.rectTransform.anchoredPosition = new Vector2(column * _cellSize, -row * _cellSize);
                cell.rectTransform.sizeDelta = new Vector2(_cellSize, _cellSize);
                _cellImages[i] = cell;

                var icon = UiKit.Rect("Icon", cell.transform).gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.rectTransform.Stretch(_cellSize * 0.14f, _cellSize * 0.14f, _cellSize * 0.14f, _cellSize * 0.14f);
                _cellIcons[i] = icon;

                var tag = UiKit.Label(cell.transform, "", _cellSize * 0.32f, UiKit.Accent, TextAlignmentOptions.TopRight, true);
                tag.rectTransform.Stretch(2, 4, 0, 0);
                _cellTags[i] = tag;
            }
        }

        private void Draw2DCell(int index, int row, int column, string symbol)
        {
            var cell = _cellImages[index];
            var icon = _cellIcons[index];
            var tag = _cellTags[index];
            // same checkerboard as the 3D board, which is laid out from the bottom-right corner
            var light = ((_draft.height - row) + (_draft.width - column)) % 2 == 0;
            cell.sprite = null;
            cell.color = symbol == LevelData.Pit ? _pitColor : light ? _lightColor : _darkColor;
            icon.enabled = false;
            icon.color = Color.white;
            tag.text = "";

            if (symbol == LevelData.Door)
            {
                cell.color = UiKit.Accent;
                tag.text = "door";
                tag.color = Color.white;
                tag.alignment = TextAlignmentOptions.Center;
                return;
            }
            tag.alignment = TextAlignmentOptions.TopRight;
            tag.color = UiKit.Accent;

            var tool = Array.Find(Tools, t => t.Symbol == LevelData.EnemyKind(symbol) && t.Sprite != null && symbol != LevelData.Floor);
            if (symbol == LevelData.Start)
                tool = Tools[2];
            if (tool == null)
                return;
            icon.enabled = true;
            icon.sprite = UiKit.Sprite(tool.Sprite);
            if (LevelData.IsEnemy(symbol))
            {
                icon.color = _enemyTint;
                if (LevelData.IsSleeper(symbol))
                    tag.text = "z";
            }
            else if (LevelData.IsPowerUp(symbol))
            {
                icon.color = UiKit.Accent;
                tag.text = "+";
            }
            else if (symbol == LevelData.Exit)
            {
                icon.color = UiKit.Accent;
            }
        }

        #endregion

        #region Interface

        private void BuildUi()
        {
            _canvas = UiKit.CreateCanvas("Level maker UI");
            var root = _canvas.transform;

            // 2D board, under everything else
            _board2D = UiKit.Rect("Board 2D", root);
            _board2D.anchorMin = _board2D.anchorMax = _board2D.pivot = new Vector2(0.5f, 0.5f);
            _board2D.anchoredPosition = new Vector2(10, -12);

            BuildTopBar(root);
            BuildPalette(root);
            BuildSidePanel(root);

            var hintBar = UiKit.Panel(root, "Hint", new Color(0.06f, 0.08f, 0.23f, 0.7f), 18);
            hintBar.raycastTarget = false;
            hintBar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(980, 36));
            _hint = UiKit.Label(hintBar.transform, "", 16, UiKit.Muted, TextAlignmentOptions.Center);
            _hint.rectTransform.Stretch(10, 10);

            BuildPublishedPanel(root);
        }

        private void BuildTopBar(Transform root)
        {
            var bar = UiKit.Rect("Top bar", root);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1);
            bar.sizeDelta = new Vector2(0, 76);
            bar.anchoredPosition = Vector2.zero;
            var background = bar.gameObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.08f, 0.23f, 0.7f);

            var home = UiKit.IconButton(bar, "Icons/back_icon", BackToMenu, 34);
            ((RectTransform)home.transform).Place(new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(52, 52));

            var title = UiKit.Label(bar, "Level maker", 32, null, TextAlignmentOptions.MidlineLeft, true);
            title.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(84, 0), new Vector2(260, 60));

            _view2D = UiKit.Button(bar, "2D", () => SetView(false), 20);
            ((RectTransform)_view2D.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(-44, 0), new Vector2(84, 42));
            _view3D = UiKit.Button(bar, "3D", () => SetView(true), 20);
            ((RectTransform)_view3D.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(44, 0), new Vector2(84, 42));

            var actions = UiKit.Row(bar, "Actions", 10);
            ((RectTransform)actions.transform).Place(new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(560, 44));
            UiKit.Button(actions.transform, "New", NewLevel, 19);
            UiKit.Button(actions.transform, "Undo", Undo, 19);
            UiKit.Button(actions.transform, "Redo", Redo, 19);
            UiKit.Button(actions.transform, "Test", Test, 21, UiKit.Accent).Size(-1, 120, 1.3f);
            _publishButton = UiKit.Button(actions.transform, "Publish", Publish, 21);
            _publishButton.Size(-1, 130, 1.4f);
        }

        private void BuildPalette(Transform root)
        {
            var panel = UiKit.Panel(root, "Palette", UiKit.PanelColor, 16);
            panel.rectTransform.Place(new Vector2(0, 1), new Vector2(20, -96), new Vector2(262, 690));
            UiKit.Column(panel.rectTransform, 6, 16);

            string group = null;
            GridLayoutGroup grid = null;
            for (var i = 0; i < Tools.Length; i++)
            {
                var tool = Tools[i];
                if (tool.Group != group)
                {
                    group = tool.Group;
                    if (i > 0)
                        UiKit.Spacer(panel.transform, 2);
                    UiKit.Heading(panel.transform, group);
                    grid = UiKit.Rect(group, panel.transform).gameObject.AddComponent<GridLayoutGroup>();
                    grid.cellSize = new Vector2(52, 52);
                    grid.spacing = new Vector2(6, 6);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 4;
                    var rows = Mathf.CeilToInt(Array.FindAll(Tools, t => t.Group == group).Length / 4f);
                    grid.Size(rows * 52 + (rows - 1) * 6);
                }
                var index = i;
                var tile = UiKit.Panel(grid.transform, tool.Label, UiKit.ButtonColor, 10);
                var outline = tile.gameObject.AddComponent<Outline>();
                outline.effectColor = UiKit.Accent;
                outline.effectDistance = new Vector2(2, -2);
                outline.enabled = false;
                tile.gameObject.AddComponent<Button>().onClick.AddListener(() => SelectTool(index));
                _toolTiles.Add(tile);

                var icon = UiKit.Rect("Icon", tile.transform).gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.rectTransform.Stretch(9, 9, 9, 9);
                if (tool.Sprite != null)
                {
                    icon.sprite = UiKit.Sprite(tool.Sprite);
                    icon.preserveAspect = true;
                    icon.color =
                        tool.Group == "Enemies" ? new Color(0.62f, 0.6f, 0.9f)
                        : tool.Group == "Power-ups" || tool.Symbol == LevelData.Exit ? UiKit.Accent
                        : Color.white;
                }
                else
                {
                    icon.color =
                        tool.Symbol == LevelData.Pit ? _pitColor
                        : tool.Symbol == LevelData.Door ? UiKit.Accent
                        : _lightColor;
                }
            }

            UiKit.Spacer(panel.transform, 2);
            UiKit.Heading(panel.transform, "Enemies wake up");
            var wake = UiKit.Row(panel.transform, "Wake", 6);
            wake.Size(36);
            _wakeNow = UiKit.Button(wake.transform, "Right away", () => SetSleepers(false), 16);
            _wakeNear = UiKit.Button(wake.transform, "When near", () => SetSleepers(true), 16);
            SetSleepers(_sleepers);

            UiKit.Spacer(panel.transform, 4);
            _toolName = UiKit.Label(panel.transform, "", 19, UiKit.TextColor, TextAlignmentOptions.Left, true);
            _toolName.Size(28);
        }

        private void BuildSidePanel(Transform root)
        {
            var panel = UiKit.Panel(root, "Side panel", UiKit.PanelColor, 16);
            panel.rectTransform.Place(new Vector2(1, 1), new Vector2(-20, -96), new Vector2(262, 690));
            UiKit.Column(panel.rectTransform, 8, 16);

            UiKit.Heading(panel.transform, "Name");
            _nameInput = UiKit.Input(panel.transform, "The queen's corridor", LevelData.MaxNameLength, 18);
            _nameInput.Size(40);
            _nameInput.SetTextWithoutNotify(_draft.name);
            _nameInput.onEndEdit.AddListener(_ => SaveDraft());

            UiKit.Heading(panel.transform, "Author");
            _authorInput = UiKit.Input(panel.transform, "Your name", LevelData.MaxAuthorLength, 18);
            _authorInput.Size(40);
            _authorInput.SetTextWithoutNotify(_draft.author);
            _authorInput.onEndEdit.AddListener(_ => SaveDraft());

            UiKit.Spacer(panel.transform, 4);
            UiKit.Heading(panel.transform, "Board size");
            _widthLabel = SizeRow(panel.transform, "Width", d => Resize(d, 0));
            _heightLabel = SizeRow(panel.transform, "Height", d => Resize(0, d));

            UiKit.Spacer(panel.transform, 4);
            UiKit.Heading(panel.transform, "Ready to publish");
            foreach (var text in new[] { "Start square", "Exit", "Beaten in a test" })
            {
                var row = UiKit.Row(panel.transform, text, 10);
                row.childForceExpandWidth = false;
                row.childAlignment = TextAnchor.MiddleLeft;
                row.Size(26);
                var dot = UiKit.Panel(row.transform, "Dot", UiKit.Muted, 7);
                dot.Size(14, 14);
                dot.GetComponent<LayoutElement>().minWidth = 14;
                var label = UiKit.Label(row.transform, text, 18);
                label.Size(26, 200);
                _checks.Add((dot, label));
            }

            UiKit.Spacer(panel.transform, 6);
            _status = UiKit.Label(panel.transform, "", 17, UiKit.Muted, TextAlignmentOptions.TopLeft, true);
            _status.overflowMode = TextOverflowModes.Overflow;
            _status.Size(110);
        }

        private TextMeshProUGUI SizeRow(Transform parent, string label, Action<int> change)
        {
            var row = UiKit.Row(parent, label, 6);
            row.Size(36);
            var name = UiKit.Label(row.transform, label, 18, null, TextAlignmentOptions.MidlineLeft);
            name.Size(36, 90, 1);
            UiKit.Button(row.transform, "−", () => change(-1), 22).Size(36, 40, 0);
            var value = UiKit.Label(row.transform, "", 19, null, TextAlignmentOptions.Center);
            value.Size(36, 40, 0);
            UiKit.Button(row.transform, "+", () => change(1), 22).Size(36, 40, 0);
            return value;
        }

        private void BuildPublishedPanel(Transform root)
        {
            var dim = UiKit.Rect("Published", root).Stretch().gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.1f, 0.75f);
            _publishedPanel = dim.gameObject;

            var card = UiKit.Panel(dim.transform, "Card", new Color(0.1f, 0.12f, 0.33f, 0.98f), 20);
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 330));
            UiKit.Column(card.rectTransform, 12, 28);
            UiKit.Label(card.transform, "Published", 34, null, TextAlignmentOptions.Center, true).Size(48);
            UiKit.Label(card.transform, "Players can find it in Community levels, or open it with this code:", 18, UiKit.Muted, TextAlignmentOptions.Center).Size(50);
            _publishedCode = UiKit.Label(card.transform, "", 46, UiKit.Accent, TextAlignmentOptions.Center);
            _publishedCode.characterSpacing = 12;
            _publishedCode.Size(64);
            var buttons = UiKit.Row(card.transform, "Buttons", 10);
            buttons.Size(46);
            UiKit.Button(buttons.transform, "Copy code", () =>
            {
                GUIUtility.systemCopyBuffer = _draft.code;
                SetStatus("Code " + _draft.code + " copied.", UiKit.Good);
            }, 18);
            UiKit.Button(buttons.transform, "Community", () => CustomLevelSession.LoadScene(CustomLevelSession.CommunityScene), 18);
            UiKit.Button(buttons.transform, "Keep editing", () => _publishedPanel.SetActive(false), 18, UiKit.Accent);
            _publishedPanel.SetActive(false);
        }

        private void ShowPublished(string code)
        {
            _publishedCode.text = code;
            _publishedPanel.SetActive(true);
            _publishedPanel.transform.SetAsLastSibling();
        }

        private void RefreshPanel()
        {
            _widthLabel.text = _draft.width.ToString();
            _heightLabel.text = _draft.height.ToString();
            var done = new[]
            {
                _draft.Count(LevelData.Start) == 1,
                _draft.Count(LevelData.Exit) == 1,
                CustomLevelSession.WasBeaten(_draft)
            };
            for (var i = 0; i < _checks.Count; i++)
            {
                _checks[i].dot.color = done[i] ? UiKit.Good : new Color(1, 1, 1, 0.2f);
                _checks[i].label.color = done[i] ? UiKit.TextColor : UiKit.Muted;
            }
            _publishButton.SetFill(done[0] && done[1] && done[2] ? UiKit.Accent : UiKit.ButtonColor);
        }

        private void SetStatus(string message, Color color)
        {
            _status.text = message;
            _status.color = color;
        }

        #endregion

        private void OnDestroy()
        {
            if (_doorMaterial != null)
                Destroy(_doorMaterial);
            if (_hover != null)
                Destroy(_hover);
        }
    }
}
