using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A text of the table that is written on a board in the scene, such as the one of the closed fence. The model has a blank board, so
    /// the text follows the language of the player. It is read along +Z.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldSign : MonoBehaviour
    {
        private const float PixelsPerMetre = 160f;
        private const int Smallest = 36, Largest = 84;

        [Tooltip("Id of the text in text.json.")]
        [SerializeField] private string _textId;
        [Tooltip("Width and height of the text in metres.")]
        [SerializeField] private Vector2 _size = new Vector2(4f, 1f);

        private ITextTable _table;
        private Text _text;

        /// <summary>Gets the text on the board, or null before <see cref="Prepare"/>.</summary>
        public string Shown => _text != null ? _text.text : null;

        /// <summary>Sets what it shows. For the builder of the scene and for tests.</summary>
        /// <param name="textId">Id of the text in text.json.</param>
        /// <param name="size">Width and height of the text in metres.</param>
        public void Configure(string textId, Vector2 size)
        {
            _textId = textId;
            _size = size;
        }

        /// <summary>Writes the text and follows the language from now on. Call it once.</summary>
        /// <param name="table">The texts.</param>
        /// <param name="font">Font of all texts.</param>
        public void Prepare(ITextTable table, Font font)
        {
            _table = table;
            var board = new GameObject("Text", typeof(RectTransform), typeof(Canvas));
            board.layer = gameObject.layer;
            var place = (RectTransform)board.transform;
            place.SetParent(transform, false);
            place.sizeDelta = PixelsPerMetre * _size;
            place.localScale = Vector3.one / PixelsPerMetre;
            board.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            _text = board.AddComponent<Text>();
            _text.font = font;
            _text.fontStyle = FontStyle.Bold;
            _text.color = HudFactory.ColourOf(UiTokens.Ink);
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Truncate;
            _text.resizeTextForBestFit = true;
            _text.resizeTextMinSize = Smallest;
            _text.resizeTextMaxSize = Largest;
            _text.supportRichText = false;
            _text.raycastTarget = false;
            _table.Changed += Write;
            Write();
        }

        private void Write()
        {
            _text.text = _table.Get(_textId);
        }

        private void OnDestroy()
        {
            if (_table != null)
            {
                _table.Changed -= Write;
            }
        }
    }
}
