using System;
using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The shop of the sneakers and the one of the trails (UI_DESIGN.md section 6.5): cards at the right, the chosen item large at the left
    /// and one button that spends Medals or changes the trail. Tavi always wears the best pair, so an older pair has no button.
    /// </summary>
    internal sealed class ShopScreen : MenuScreen
    {
        private const float Room = 20f, PreviewSneaker = 420f, VeilStrength = 0.82f;

        // Room for larger letters under the large picture, from top to bottom.
        private const float NameRoom = 74f, BenefitRoom = 57f, ReasonRoom = 48f;

        // The badge is a hexagon with its points to the left and right, so a wide text has less room than the badge is wide. "x1.45" is longer
        // than "+15" and gets a larger one.
        private const int SparksSize = 66;
        private const float SparksBadge = 150f, SparksRoom = 88f, FactorBadge = 176f, FactorRoom = 118f;

        // Name, benefit and reason stand on the picture of the menu, and the veil lets its bright places through.
        private const float LineEdge = 4f;
        private const uint PreviewTop = 0xFFF9ECFFu;

        private readonly GearOffer _offer;
        private readonly bool _trails;
        private readonly ShapeGraphic _veil;
        private readonly RectTransform _preview;
        private readonly ShapeGraphic _previewPlate;
        private readonly RawImage _sneaker;
        private readonly KitPop _pop;
        private readonly TrailPreview _run;
        private readonly RectTransform _badge;
        private readonly Text _badgeText;
        private readonly Text _name;
        private readonly Text _benefit;
        private readonly Text _reason;
        private readonly HudFactory.PlateButton _button;
        private readonly RectTransform _window;
        private readonly RectTransform _list;
        private readonly ScrollRect _scroll;
        private readonly RectTransform _track;
        private readonly RectTransform _thumb;
        private readonly ShopCard[] _cards;
        private int _chosen;
        private int _owned = -1;
        private int _worn = -1;
        private int _medals = -1;

        /// <summary>Creates the shop.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="pictures">The pictures.</param>
        /// <param name="offer">Prices and factors.</param>
        /// <param name="trails">True for the trails, false for the sneakers.</param>
        /// <param name="back">What the Back button does.</param>
        public ShopScreen(UiContext ui, Transform parent, UiPictures pictures, GearOffer offer, bool trails, Action back)
            : base(ui, parent, trails ? "Trails" : "Sneakers", trails ? TextIds.Trails : TextIds.Sneakers, back)
        {
            _offer = offer;
            _trails = trails;
            _veil = HudFactory.Shape("Veil", Ground, default, (mesh, w, h) =>
            {
                uint veil = UiTokens.WithAlpha(UiTokens.Ink, VeilStrength);
                mesh.Blend(0f, 0f, w, h, veil, veil);
            });

            // No mask here, and the badge comes before the picture: so its shapes and its text are drawn together with all others.
            _preview = HudFactory.Node("Preview", Front, default);
            _previewPlate = HudFactory.Shape("Plate", _preview, default, DrawPreview);
            float badge = trails ? FactorBadge : SparksBadge;
            _badge = HudFactory.Shape("Badge", _preview, new UiRect(0f, 0f, badge, badge),
                (mesh, w, h) => IconSet.DrawHexagon(mesh, 0.5f * w, 0.5f * h, h, UiTokens.Amber, UiTokens.Ink, 12f)).rectTransform;
            _badgeText = HudFactory.Label(ui, "Text", _badge, new UiRect(0f, 0f, badge, badge), trails ? UiTokens.Button : SparksSize, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            if (trails)
            {
                _run = new TrailPreview(ui, _preview, pictures);
            }
            else
            {
                _sneaker = HudFactory.Picture("Sneaker", _preview, default, pictures.sneakers, UiTokens.Ink);
                _sneaker.enabled = pictures.sneakers != null;
                _pop = _sneaker.gameObject.AddComponent<KitPop>();
                _pop.enabled = false;
            }

            _name = HudFactory.Label(ui, "Name", Front, default, UiTokens.Button, UiTokens.Cream);
            _benefit = HudFactory.Label(ui, "Benefit", Front, default, UiTokens.Body, UiTokens.Amber);
            _reason = HudFactory.Label(ui, "Reason", Front, default, UiTokens.Label, UiTokens.Cream, TextAnchor.MiddleCenter);
            foreach (Text line in new[] { _name, _benefit, _reason })
            {
                line.gameObject.AddComponent<InkOutline>().Configure(LineEdge);
            }

            _button = HudFactory.Button(ui, "Act", Front, new UiRect(0f, 0f, 600f, 144f), ButtonLook.Primary, UiIcon.Medal, Act);
            _window = HudFactory.Node("Cards", Front, default);
            _window.gameObject.AddComponent<KitHitArea>();
            _window.gameObject.AddComponent<RectMask2D>();
            _list = HudFactory.Node("List", _window, default);
            _cards = new ShopCard[trails ? offer.TrailCount + 1 : offer.lastPair];
            for (int i = 0; i < _cards.Length; i++)
            {
                int item = i;
                _cards[i] = new ShopCard(ui, _list, "Card" + NumberText.Whole(i, false), Shift(ui.Layout.Menu.Card(i)), (face, area) => Art(face, area, item, pictures), () => Choose(item));
            }

            _scroll = _window.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.viewport = _window;
            _scroll.content = _list;
            _scroll.scrollSensitivity = 40f;
            _track = HudFactory.Shape("Track", Front, default,
                (mesh, w, h) => mesh.Box(0f, 0f, w, h, 0.5f * w, UiTokens.WithAlpha(UiTokens.Cream, 0.3f))).rectTransform;
            _thumb = HudFactory.Shape("Thumb", _track, default, (mesh, w, h) => mesh.Box(0f, 0f, w, h, 0.5f * w, UiTokens.Cream)).rectTransform;
        }

        private float ListHeight => Ui.Layout.Menu.CardsHeight(_cards.Length) + 2f * Room;

        /// <inheritdoc/>
        public override void Place()
        {
            base.Place();
            HudLayout layout = Ui.Layout;
            MenuLayout menu = layout.Menu;
            HudFactory.Put(_veil.rectTransform, new UiRect(0f, 0f, layout.Width, HudLayout.Height));
            _veil.Redraw();
            UiRect preview = menu.Preview;
            HudFactory.Put(_preview, new UiRect(preview.X, preview.Y, preview.W, preview.H + UiTokens.Drop));
            HudFactory.Put(_previewPlate.rectTransform, new UiRect(0f, 0f, preview.W, preview.H));
            _previewPlate.Redraw();
            HudFactory.Put(_badge, new UiRect(preview.W - 20f - _badge.sizeDelta.x, 18f, _badge.sizeDelta.x, _badge.sizeDelta.y));
            if (_trails)
            {
                _run.Place(preview.W, preview.H);
            }
            else
            {
                HudFactory.Put(_sneaker.rectTransform, UiRect.Around(0.5f * preview.W, 0.5f * preview.H - 5f, PreviewSneaker, PreviewSneaker));
            }

            UiRect text = menu.ShopText;
            HudFactory.Put(_name.rectTransform, new UiRect(text.X, text.Y, text.W, 62f));
            HudFactory.Put(_benefit.rectTransform, new UiRect(text.X, text.Y + 62f, text.W, 54f));
            HudFactory.Put(_reason.rectTransform, menu.ShopReason);
            _button.Place(menu.ShopButton);
            HudFactory.Put(_window, menu.Cards.Grow(Room));
            HudFactory.Put(_list, new UiRect(0f, 0f, menu.Cards.W + 2f * Room, ListHeight));
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i].Place(Shift(menu.Card(i)));
            }

            HudFactory.Put(_track, menu.ScrollBar);
            _track.gameObject.SetActive(ListHeight > menu.Cards.H + 2f * Room);
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            base.Translate();
            _medals = -1;
        }

        /// <inheritdoc/>
        protected override void Choose(in HudModel model, ProgressData data)
        {
            Read(model, data);
            _button.Button.Guard(UiTokens.GuardSeconds);
            Choose(_owned + 1 < _cards.Length ? _owned + 1 : _worn);

            // Place has put the list to its top. The chosen card comes into the second row of the window.
            MenuLayout menu = Ui.Layout.Menu;
            float most = Mathf.Max(0f, ListHeight - menu.Cards.H - 2f * Room);
            _scroll.StopMovement();
            _list.anchoredPosition += new Vector2(0f, Mathf.Clamp(menu.Card(_chosen).Y - menu.Card(menu.Columns).Y, 0f, most));
        }

        /// <inheritdoc/>
        protected override void Refresh(in HudModel model, ProgressData data, float dt)
        {
            int owned = _owned;
            if (Read(model, data))
            {
                WriteCards();
                WriteChoice();
                if (_owned > owned && !_trails && !Ui.LessMotion)
                {
                    _pop.enabled = false;
                    _pop.enabled = true;
                }
            }

            if (_trails)
            {
                _run.Tick(dt);
            }

            MoveThumb();
        }

        // Items count from 0: pair 1 is item 0, and running without a trail is item 0 as well.
        private bool Read(in HudModel model, ProgressData data)
        {
            int owned = data == null ? 0 : _trails ? data.trails : data.sneakers - 1;
            int worn = data == null ? 0 : _trails ? data.trailWorn : data.sneakers - 1;
            if (owned == _owned && worn == _worn && model.Medals == _medals)
            {
                return false;
            }

            _owned = owned;
            _worn = worn;
            _medals = model.Medals;
            return true;
        }

        private ItemState StateOf(int item)
        {
            return item == _worn ? ItemState.Worn
                : item <= _owned ? ItemState.Owned
                : item > _owned + 1 ? ItemState.Locked
                : _medals >= PriceOf(item) ? ItemState.Ready
                : ItemState.Short;
        }

        private int PriceOf(int item)
        {
            return _trails ? _offer.TrailPrice(item) : _offer.Price(item + 1);
        }

        private string NameOf(int item)
        {
            return Ui.Text.Get(_trails ? TextIds.TrailName[item] : TextIds.PairName[item]);
        }

        private string BenefitOf(int item)
        {
            if (_trails)
            {
                return Ui.Text.Format(TextIds.TrailSparks, NumberText.Decimal(_offer.TrailFactor(item), 2, Ui.Vietnamese));
            }

            int sparks = _offer.Sparks(item + 1);
            return sparks == 1 ? Ui.Text.Get(TextIds.GearStepOne) : Ui.Text.Format(TextIds.GearStep, sparks);
        }

        private void WriteCards()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                ItemState state = StateOf(i);
                _cards[i].Write(state, NameOf(i), BenefitOf(i), LineOf(i, state));
                _cards[i].Choose(i == _chosen);
            }
        }

        private string LineOf(int item, ItemState state)
        {
            switch (state)
            {
                case ItemState.Worn:
                    return Ui.Text.Get(_trails ? TextIds.CardUsing : TextIds.CardWearing);
                case ItemState.Owned:
                    return Ui.Text.Get(TextIds.CardOwned);
                case ItemState.Ready:
                    return Ui.Amount(PriceOf(item));
                case ItemState.Short:
                    return Ui.Text.Format(TextIds.CardMore, Ui.Amount(PriceOf(item) - _medals));
                default:
                    return Ui.Text.Get(_trails ? TextIds.CardTrailFirst : TextIds.CardPairFirst);
            }
        }

        private void Choose(int item)
        {
            _chosen = item;
            WriteCards();
            WriteChoice();
        }

        private void WriteChoice()
        {
            ItemState state = StateOf(_chosen);
            float width = Ui.Layout.Menu.ShopText.W;
            HudFactory.Fit(_name, NameOf(_chosen), UiTokens.Button, width, NameRoom);
            string benefit = !_trails && _chosen > _worn
                ? Ui.Text.Format(TextIds.ShopNow, _offer.Sparks(_worn + 1), _offer.Sparks(_chosen + 1))
                : BenefitOf(_chosen);
            HudFactory.Fit(_benefit, benefit, UiTokens.Body, width, BenefitRoom);
            HudFactory.Fit(_reason, ReasonOf(state), UiTokens.Label, width, ReasonRoom);
            _reason.color = HudFactory.ColourOf(state == ItemState.Short ? UiTokens.Amber : UiTokens.Cream);
            WriteButton(state);
            if (_trails)
            {
                HudFactory.Fit(_badgeText, Ui.Text.Format(TextIds.Multiplier, NumberText.Decimal(_offer.TrailFactor(_chosen), 2, Ui.Vietnamese)),
                    UiTokens.Button, FactorRoom);
            }
            else
            {
                HudFactory.Fit(_badgeText, "+" + Ui.Amount(_offer.Sparks(_chosen + 1)), SparksSize, SparksRoom);
            }

            if (_trails)
            {
                _run.Choose(_chosen, state == ItemState.Locked);
                return;
            }

            _sneaker.uvRect = UiPictures.SneakerCell(_chosen + 1);
            _sneaker.color = state == ItemState.Locked ? new Color(0f, 0f, 0f, 0.3f) : Color.white;
        }

        private string ReasonOf(ItemState state)
        {
            int left = _medals - PriceOf(_chosen);
            switch (state)
            {
                case ItemState.Ready:
                    return Ui.Text.Format(TextIds.GearLeft, Ui.Amount(left));
                case ItemState.Short:
                    return left == -1 ? Ui.Text.Get(TextIds.GearMoreOne) : Ui.Text.Format(TextIds.GearMore, Ui.Amount(-left));
                case ItemState.Locked:
                    return Ui.Text.Get(_trails ? TextIds.ShopTrailFirst : TextIds.ShopPairFirst);
                case ItemState.Owned:
                    return _trails ? string.Empty : Ui.Text.Get(TextIds.ShopBestPair);
                default:
                    return string.Empty;
            }
        }

        private void WriteButton(ItemState state)
        {
            switch (state)
            {
                case ItemState.Ready:
                case ItemState.Short:
                    _button.Set(state == ItemState.Ready, UiIcon.Medal, Ui.Text.Format(TextIds.GearGet, Ui.Amount(PriceOf(_chosen))));
                    break;
                case ItemState.Locked:
                    _button.Set(false, UiIcon.Lock, Ui.Text.Get(TextIds.ShopLocked));
                    break;
                case ItemState.Worn:
                    _button.Set(false, UiIcon.Tick, Ui.Text.Get(_trails ? TextIds.ShopUsing : TextIds.GearWearing));
                    break;
                default:
                    _button.Set(_trails, _trails ? UiIcon.None : UiIcon.Tick, Ui.Text.Get(_trails ? TextIds.ShopUse : TextIds.ShopOwned));
                    break;
            }
        }

        private void Act()
        {
            if (StateOf(_chosen) == ItemState.Ready)
            {
                Ui.Raise(_trails ? UiCommand.BuyTrail : UiCommand.BuySneakers, _trails ? _chosen : _chosen + 1);
            }
            else if (_trails && StateOf(_chosen) == ItemState.Owned)
            {
                Ui.Raise(UiCommand.WearTrail, _chosen);
            }
        }

        private void MoveThumb()
        {
            float shown = Ui.Layout.Menu.Cards.H;
            float whole = ListHeight - 2f * Room;
            if (whole <= shown)
            {
                return;
            }

            float height = shown * shown / whole;
            float top = (1f - Mathf.Clamp01(_scroll.verticalNormalizedPosition)) * (shown - height);
            var place = new UiRect(0f, top, Ui.Layout.Menu.ScrollBar.W, height);
            if (_thumb.sizeDelta.y != height || _thumb.anchoredPosition.y != -place.CentreY)
            {
                HudFactory.Put(_thumb, place);
            }
        }

        private Graphic Art(Transform face, UiRect area, int item, UiPictures pictures)
        {
            if (_trails)
            {
                return HudFactory.Shape("Art", face, UiRect.Around(area.CentreX, area.CentreY, 190f, 128f),
                    (mesh, w, h) => TrailArt.DrawCard(mesh, item, w, h));
            }

            RawImage picture = HudFactory.Picture("Art", face, area, pictures.sneakers, UiTokens.Ink);
            picture.uvRect = UiPictures.SneakerCell(item + 1);
            picture.enabled = pictures.sneakers != null;
            return picture;
        }

        private static UiRect Shift(in UiRect card)
        {
            return new UiRect(card.X + Room, card.Y + Room, card.W, card.H);
        }

        private void DrawPreview(ShapeMesh mesh, float w, float h)
        {
            const float Frame = UiTokens.Stroke;
            const float Round = UiTokens.RadiusPanel;
            mesh.Plate(0f, 0f, w, h, Round, UiTokens.CreamInset, UiTokens.Drop, 0f);
            mesh.Box(Frame, Frame, w - 2f * Frame, 2f * Round, Round - Frame, PreviewTop);
            mesh.BlendDown(Frame, Round, w - 2f * Frame, h - 2f * Round, PreviewTop, UiTokens.CreamInset);
            float middle = h - (_trails ? 180f : 94f);
            for (int i = 0; i < 6; i++)
            {
                float share = 1f - i / 6f;
                mesh.Begin();
                mesh.Arc(0.5f * w, middle, 220f * share, 60f * share, 0f, 360f);
                mesh.Fill(UiTokens.WithAlpha(UiTokens.Indigo, 0.05f));
            }
        }
    }
}
