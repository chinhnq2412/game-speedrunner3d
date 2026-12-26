using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The feel values of the snow under the feet. The asset is filled from Data/Art/snow-tiers.json; a person may turn single
    /// values here while the file stays the record of the design. The active set is "default"; "soft" is only for comparison.
    /// </summary>
    [CreateAssetMenu(menuName = "Speed Runner/Snow Tuning")]
    public sealed class SnowTuning : ScriptableObject
    {
        /// <summary>Name of the set that counts unless a person chooses the other one.</summary>
        public const string DefaultSet = "default", SoftSet = "soft";

        [Tooltip("\"default\" is the snow the owner asked for. \"soft\" is the calmer set for a comparison.")]
        [SerializeField] private string _activeSet = DefaultSet;
        [SerializeField] private SnowTiersData _values = new SnowTiersData();

        /// <summary>All numbers.</summary>
        public SnowTiersData Values => _values;

        /// <summary>Name of the active set.</summary>
        /// <exception cref="ArgumentException">There is no such set.</exception>
        public string ActiveSet
        {
            get => _activeSet;
            set
            {
                if (Find(_values, value) == null)
                {
                    throw new ArgumentException("no snow set named " + value, nameof(value));
                }

                _activeSet = value;
            }
        }

        /// <summary>The set that is used now.</summary>
        /// <exception cref="InvalidOperationException">The asset was never filled.</exception>
        public SnowSet Active => Find(_values, _activeSet) ?? throw new InvalidOperationException("SnowTuning is empty: fill it from snow-tiers.json");

        /// <summary>Takes all numbers from the design file and makes the default set active.</summary>
        /// <param name="data">Content of snow-tiers.json.</param>
        /// <exception cref="ArgumentNullException">There is no data.</exception>
        /// <exception cref="FormatException">The data does not fit this code.</exception>
        public void Fill(SnowTiersData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            data.Check();
            _values = data;
            _activeSet = DefaultSet;
        }

        /// <summary>Finds a set by name.</summary>
        /// <param name="data">The numbers.</param>
        /// <param name="id">Name of the set.</param>
        /// <returns>The set, or null.</returns>
        public static SnowSet Find(SnowTiersData data, string id)
        {
            // A plain loop: every step of a runner asks this, and a lambda would make garbage each time.
            if (data?.sets != null)
            {
                foreach (SnowSet set in data.sets)
                {
                    if (set.id == id)
                    {
                        return set;
                    }
                }
            }

            return null;
        }
    }
}
