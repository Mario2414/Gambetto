using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gambetto.Scripts.Community
{
    /// <summary>The Community levels screen: browse, search and play levels from the server.</summary>
    public class CommunityBrowser : MonoBehaviour
    {
        private static LevelSort _sort = LevelSort.New;

        private readonly Dictionary<LevelSort, Button> _sortButtons = new();
        private TMP_InputField _search;
        private TMP_InputField _codeInput;
        private RectTransform _list;
        private TextMeshProUGUI _status;
        private Button _emptyButton;
        private int _requestId;
        private bool _loadingLevel;

        private void Start()
        {
            Time.timeScale = 1f;
            BuildUi();
            Refresh();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (_codeInput.isFocused || _codeInput.text.Trim().Length > 0 && !_search.isFocused)
                    PlayCode();
                else if (_search.isFocused || _search.text.Length > 0)
                    Refresh();
            }
        }

        private void BuildUi()
        {
            var root = UiKit.CreateCanvas("Community UI").transform;

            var back = UiKit.IconButton(root, "Icons/back_icon", () => CustomLevelSession.LoadScene("MainMenu"), 34);
            ((RectTransform)back.transform).Place(new Vector2(0, 1), new Vector2(40, -28), new Vector2(52, 52));
            var title = UiKit.Label(root, "Community levels", 44, null, TextAlignmentOptions.Center, true);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(700, 64));

            var make = UiKit.Button(root, "Make a level", () => CustomLevelSession.LoadScene(CustomLevelSession.EditorScene), 19, UiKit.Accent);
            ((RectTransform)make.transform).Place(new Vector2(1, 1), new Vector2(-40, -32), new Vector2(180, 44));

            // controls
            var controls = UiKit.Row(root, "Controls", 10);
            controls.childForceExpandWidth = false;
            ((RectTransform)controls.transform).Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(1100, 44));
            foreach (var (sort, label) in new[] { (LevelSort.New, "New"), (LevelSort.Top, "Top rated"), (LevelSort.Played, "Most played") })
            {
                var button = UiKit.Button(controls.transform, label, () => SetSort(sort), 18);
                button.Size(44, 140);
                _sortButtons[sort] = button;
            }
            _search = UiKit.Input(controls.transform, "Search by name or author", 40, 18);
            _search.Size(44, 330);
            _search.onSubmit.AddListener(_ => Refresh());
            UiKit.Button(controls.transform, "Search", Refresh, 18).Size(44, 100);
            _codeInput = UiKit.Input(controls.transform, "Code", 6, 18);
            _codeInput.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            _codeInput.Size(44, 100);
            UiKit.Button(controls.transform, "Play code", PlayCode, 18).Size(44, 120);

            // list
            var listPanel = UiKit.Panel(root, "List", UiKit.PanelColor, 18);
            listPanel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(1100, 690));
            var scroll = listPanel.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40;
            var viewport = UiKit.Rect("Viewport", listPanel.transform).Stretch(8, 8, 8, 8);
            viewport.gameObject.AddComponent<RectMask2D>();
            _list = UiKit.Rect("Content", viewport);
            _list.anchorMin = new Vector2(0, 1);
            _list.anchorMax = new Vector2(1, 1);
            _list.pivot = new Vector2(0.5f, 1);
            _list.sizeDelta = Vector2.zero;
            UiKit.Column(_list, 8, 8);
            _list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = _list;

            _status = UiKit.Label(listPanel.transform, "", 22, UiKit.Muted, TextAlignmentOptions.Center, true);
            _status.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(900, 120));
            _emptyButton = UiKit.Button(listPanel.transform, "Make a level", () => CustomLevelSession.LoadScene(CustomLevelSession.EditorScene), 19, UiKit.Accent);
            ((RectTransform)_emptyButton.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(200, 46));
            _emptyButton.gameObject.SetActive(false);

            UpdateSortButtons();
        }

        private void SetSort(LevelSort sort)
        {
            _sort = sort;
            UpdateSortButtons();
            Refresh();
        }

        private void UpdateSortButtons()
        {
            foreach (var pair in _sortButtons)
                pair.Value.SetFill(pair.Key == _sort ? UiKit.Accent : UiKit.ButtonColor);
        }

        private void Refresh()
        {
            var id = ++_requestId;
            ShowMessage("Loading levels…", false);
            CommunityApi.Instance.ListLevels(
                _sort,
                _search.text.Trim(),
                levels =>
                {
                    if (id != _requestId)
                        return; // an older request that finished late
                    ClearList();
                    if (levels.Count == 0)
                    {
                        if (_search.text.Trim().Length > 0)
                            ShowMessage("No levels match that search.", false);
                        else
                            ShowMessage("No levels yet. Make the first one.", true);
                        return;
                    }
                    ShowMessage("", false);
                    foreach (var level in levels)
                        AddRow(level);
                },
                error =>
                {
                    if (id != _requestId)
                        return;
                    ClearList();
                    ShowMessage(error, false);
                }
            );
        }

        private void ShowMessage(string message, bool offerEditor)
        {
            _status.text = message;
            _status.gameObject.SetActive(message.Length > 0);
            _emptyButton.gameObject.SetActive(offerEditor);
        }

        private void ClearList()
        {
            foreach (Transform child in _list)
                Destroy(child.gameObject);
        }

        private void AddRow(LevelSummary level)
        {
            var row = UiKit.Panel(_list, level.code, new Color(1, 1, 1, 0.06f), 12);
            row.Size(84);

            var name = UiKit.Label(row.transform, level.name, 26, null, TextAlignmentOptions.BottomLeft);
            name.rectTransform.Stretch(24, 360, 10, 42);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            var details = UiKit.Label(
                row.transform,
                "by " + level.author + "   ·   " + level.width + " × " + level.height + "   ·   " + UiKit.Ago(level.created),
                17,
                UiKit.Muted,
                TextAlignmentOptions.TopLeft,
                true
            );
            details.rectTransform.Stretch(24, 360, 46, 8);
            details.textWrappingMode = TextWrappingModes.NoWrap;

            var stats = UiKit.Label(
                row.transform,
                UiKit.Plural(level.plays, "play") + "\n" + UiKit.Plural(level.likes, "like"),
                16,
                UiKit.Muted,
                TextAlignmentOptions.MidlineRight
            );
            stats.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-180, 0), new Vector2(150, 60));

            var code = level.code;
            var play = UiKit.Button(row.transform, "Play", () => PlayLevel(code), 20, UiKit.Accent);
            ((RectTransform)play.transform).Place(new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(130, 48));
        }

        private void PlayCode()
        {
            var code = _codeInput.text.Trim().ToUpperInvariant();
            if (code.Length != 6)
            {
                ShowMessage("Level codes have 6 letters and numbers.", false);
                return;
            }
            PlayLevel(code);
        }

        private void PlayLevel(string code)
        {
            if (_loadingLevel)
                return;
            _loadingLevel = true;
            ShowMessage("Opening " + code + "…", false);
            CommunityApi.Instance.GetLevel(
                code,
                level =>
                {
                    if (!level.Validate(out var problem))
                    {
                        _loadingLevel = false;
                        ShowMessage("This level can't be played: " + problem, false);
                        return;
                    }
                    CustomLevelSession.StartCommunity(level);
                },
                error =>
                {
                    _loadingLevel = false;
                    ShowMessage(error, false);
                }
            );
        }
    }
}
