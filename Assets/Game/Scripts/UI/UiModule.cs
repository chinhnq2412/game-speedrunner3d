using GameFactory.Core;
using GameFactory.Core.UI;
using GameFactory.Core.Unity;
using GameFactory.Core.Unity.UI;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.Runtime;
using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Puts the interface into the scene: it reads text.json, registers ITextTable and IGameUi, and connects the interface with
    /// the save and the input once all modules are composed.
    /// </summary>
    /// <remarks>
    /// It stands before GameModule in the list of the bootstrapper. The interface is built from code when the scene starts, so
    /// the scene stores only this component with its text file.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class UiModule : MonoBehaviour, IKitModule
    {
        [SerializeField] private TextAsset _texts;
        [SerializeField] private Font _font;
        [SerializeField] private GearOffer _offer = new GearOffer();
        [SerializeField] private UiPictures _pictures = new UiPictures();
        [Tooltip("Boards in the scene that carry a text of the table.")]
        [SerializeField] private WorldSign[] _signs = System.Array.Empty<WorldSign>();

        private GameUi _ui;
        private UIRoot _root;
        private IUIService _service;
        private PlayerInputHub _hub;

        /// <summary>Sets the files. Call it from the builder of the scene.</summary>
        /// <param name="texts">Data/Text/text.json.</param>
        /// <param name="offer">Prices and stands for the gear panel; null keeps the numbers of the design.</param>
        /// <param name="font">Font of all texts; null takes the built-in font.</param>
        public void Configure(TextAsset texts, GearOffer offer = null, Font font = null)
        {
            _texts = texts;
            _font = font;
            if (offer != null)
            {
                _offer = offer;
            }
        }

        /// <summary>Sets the pictures of the menu screens. Call it from the builder of the scene.</summary>
        /// <param name="pictures">The pictures.</param>
        public void SetPictures(UiPictures pictures)
        {
            _pictures = pictures;
        }

        /// <summary>Sets the boards in the scene that carry a text. Call it from the builder of the scene.</summary>
        /// <param name="signs">The boards.</param>
        public void SetSigns(WorldSign[] signs)
        {
            _signs = signs;
        }

        /// <summary>Reads the text table from its file.</summary>
        /// <param name="json">Content of text.json.</param>
        /// <returns>The table.</returns>
        public static TextTable ReadTexts(string json)
        {
            TextFile file = JsonUtility.FromJson<TextFile>(json);
            if (file == null || file.schema != TextFile.Schema || file.entries == null)
            {
                throw new System.FormatException("text.json does not have the schema " + TextFile.Schema + ".");
            }

            return new TextTable(file.entries);
        }

        /// <inheritdoc/>
        public void ConfigureServices(ServiceRegistry services)
        {
            if (_texts == null)
            {
                throw new MissingReferenceException("UiModule needs Data/Text/text.json.");
            }

            TextTable table = ReadTexts(_texts.text);
            _ui = GameUi.Create(transform, table, _font, _offer, _pictures);
            _root = _ui.gameObject.AddComponent<UIRoot>();
            _service = _root.Initialize(services.Resolve<EventBus>(), _ui.ScreenLayer, _ui.PopupLayer,
                KitHudFactory.EnsureEventSystem(transform));
            _ui.RegisterPopups(_root);
            foreach (WorldSign sign in _signs)
            {
                sign.Prepare(table, _font != null ? _font : KitSprites.Font);
            }

            services.Register<ITextTable>(table);
            services.Register<IGameUi>(_ui);
        }

        /// <inheritdoc/>
        public void Begin(GameBootstrapper scope)
        {
            scope.Services.TryResolve(out _hub);
            scope.Services.TryResolve(out IProgressService progress);

            // Optional: when the game shares its TouchControls, the stick on the screen stands exactly under the thumb.
            scope.Services.TryResolve(out TouchControls touch);

            // Only a build for a play test has it.
            scope.Services.TryResolve(out IPlayTest playTest);
            _ui.Connect(_service, progress, touch, () => _hub != null && _hub.JumpVisualHeld, playTest);
        }

        private void Update()
        {
            if (_hub != null && _hub.ConsumePausePressed())
            {
                _ui.Back();
            }
        }
    }
}
