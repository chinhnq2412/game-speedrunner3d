using System;
using System.Collections.Generic;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// The names of the batches of one build. A name is also the file of the mesh, which every build fills again, so a second batch of the
    /// same name would wipe the first one without a word.
    /// </summary>
    public sealed class BatchNames
    {
        // Two files that differ only in capitals are one file on this disk.
        private readonly HashSet<string> _taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gives a name to a batch, before its mesh is written.</summary>
        /// <param name="name">Name of the batch.</param>
        /// <exception cref="InvalidOperationException">Another batch of this build has the name.</exception>
        public void Take(string name)
        {
            if (!_taken.Add(name))
            {
                throw new InvalidOperationException("two batches of this build are called " + name + ": the second mesh would wipe the first one");
            }
        }
    }
}
