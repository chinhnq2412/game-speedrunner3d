using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>The screens behind the menu buttons.</summary>
    internal enum MenuId
    {
        None,
        Map,
        Sneakers,
        Trails
    }

    /// <summary>
    /// Says which menu button carries a badge: the next pair or trail can be paid. The badge calls until the player has opened that
    /// screen once, and calls again for the pair or trail after it.
    /// </summary>
    internal sealed class MenuNews
    {
        private int _pairSeen;
        private int _trailSeen;
        private int _tierSeen;

        /// <summary>Forgets what was seen: after a reset of the progress all badges call anew.</summary>
        public void Forget()
        {
            _pairSeen = 0;
            _trailSeen = 0;
            _tierSeen = 0;
        }

        /// <summary>Tells whether the next Overdrive tier can be taken.</summary>
        public static bool OverdriveReady(in HudModel model)
        {
            return model.OverdriveLevel > 0 && model.Level >= model.OverdriveLevel;
        }

        /// <summary>Tells whether the badge of Overdrive still calls.</summary>
        public bool OverdriveCalls(ProgressData data)
        {
            return data.overdrive + 1 != _tierSeen;
        }

        /// <summary>Remembers that the player has opened the panel of an Overdrive that is ready. Before that it only tells how far it is.</summary>
        public void LookAtOverdrive(in HudModel model, ProgressData data)
        {
            if (data != null && OverdriveReady(model))
            {
                _tierSeen = data.overdrive + 1;
            }
        }

        /// <summary>Tells whether the next pair can be paid.</summary>
        public static bool PairReady(GearOffer offer, ProgressData data)
        {
            return data != null && offer.Has(data.sneakers + 1) && data.medals >= offer.Price(data.sneakers + 1);
        }

        /// <summary>Tells whether the next trail can be paid.</summary>
        public static bool TrailReady(GearOffer offer, ProgressData data)
        {
            return data != null && data.trails < offer.TrailCount && data.medals >= offer.TrailPrice(data.trails + 1);
        }

        /// <summary>Tells whether the badge of the sneakers still calls.</summary>
        public bool PairCalls(ProgressData data)
        {
            return data.sneakers + 1 != _pairSeen;
        }

        /// <summary>Tells whether the badge of the trails still calls.</summary>
        public bool TrailCalls(ProgressData data)
        {
            return data.trails + 1 != _trailSeen;
        }

        /// <summary>Remembers that the player has opened a screen.</summary>
        public void Look(MenuId menu, ProgressData data)
        {
            if (data == null)
            {
                return;
            }

            if (menu == MenuId.Sneakers)
            {
                _pairSeen = data.sneakers + 1;
            }
            else if (menu == MenuId.Trails)
            {
                _trailSeen = data.trails + 1;
            }
        }
    }
}
