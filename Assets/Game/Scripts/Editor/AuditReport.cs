using System.Collections.Generic;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>What an audit found: faults end the step, notes are for whoever reads the log.</summary>
    internal sealed class AuditReport
    {
        private const int Shown = 5;
        private readonly List<string> _faults = new List<string>();
        private readonly List<string> _notes = new List<string>();

        /// <summary>Gets everything that is wrong.</summary>
        public IReadOnlyList<string> Faults => _faults;

        /// <summary>Gets what is worth knowing and nothing that is wrong.</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>Adds a fault.</summary>
        /// <param name="text">What is wrong, and where.</param>
        public void Fault(string text)
        {
            _faults.Add(text);
        }

        /// <summary>Adds a note.</summary>
        /// <param name="text">One line.</param>
        public void Note(string text)
        {
            _notes.Add(text);
        }

        /// <summary>Adds one fault for a list of places, with the first of them.</summary>
        /// <param name="what">What is wrong at all of them.</param>
        /// <param name="places">The places; an empty list is no fault.</param>
        public void Fault(string what, IReadOnlyList<string> places)
        {
            if (places.Count == 0)
            {
                return;
            }

            var first = new List<string>();
            for (int i = 0; i < Mathf.Min(Shown, places.Count); i++)
            {
                first.Add(places[i]);
            }

            _faults.Add(what + " at " + places.Count + " places: " + string.Join("; ", first) + (places.Count > Shown ? " and more" : string.Empty));
        }
    }
}
