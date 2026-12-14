using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gambetto.Scripts.Community
{
    /// <summary>
    /// Shown on top of a custom level: what you're playing, a quick way back to the level maker
    /// while testing, and a like button once you finish a community level.
    /// </summary>
    public class CustomLevelHud : MonoBehaviour
    {
        private Button _like;
        private bool _liked;

        private void Start()
        {
            if (!CustomLevelSession.IsActive)
                return;

            var root = UiKit.CreateCanvas("Custom level HUD", 50).transform;
            var level = CustomLevelSession.Level;
            var testing = CustomLevelSession.Mode == CustomLevelMode.Test;

            var bar = UiKit.Panel(root, "Title", new Color(0.06f, 0.08f, 0.23f, 0.7f), 20);
            bar.raycastTarget = false;
            bar.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(760, 44));
            var text = testing
                ? "Testing your level   ·   Tab: back to the level maker"
                : $"{level.name}   ·   by {level.author}";
            UiKit.Label(bar.transform, text, 19, UiKit.TextColor, TextAlignmentOptions.Center, true)
                .rectTransform.Stretch(12, 12);

            if (!testing)
            {
                _like = UiKit.Button(root, "Like this level", Like, 20, UiKit.Accent);
                ((RectTransform)_like.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(220, 50));
                _like.gameObject.SetActive(false);
                CustomLevelSession.Completed += OnCompleted;
            }
        }

        private void OnDestroy()
        {
            CustomLevelSession.Completed -= OnCompleted;
        }

        private void Update()
        {
            if (CustomLevelSession.IsActive && CustomLevelSession.Mode == CustomLevelMode.Test && Input.GetKeyDown(KeyCode.Tab))
            {
                Utils.TimeManager.ResumeTime();
                CustomLevelSession.Leave();
            }
        }

        private void OnCompleted()
        {
            if (_like != null)
                _like.gameObject.SetActive(true);
        }

        private void Like()
        {
            if (_liked)
                return;
            _liked = true;
            _like.SetText("Liked");
            _like.interactable = false;
            CommunityApi.Instance.Like(
                CustomLevelSession.Level.code,
                null,
                _ =>
                {
                    _liked = false;
                    _like.SetText("Couldn't like, try again");
                    _like.interactable = true;
                }
            );
        }
    }
}
