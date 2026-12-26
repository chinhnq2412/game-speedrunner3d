using System;
using System.Collections;
using System.Collections.Generic;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// A coroutine that always tells its end. The engine drops a coroutine that throws and tells nobody, so whoever waits for it waits
    /// for ever.
    /// </summary>
    public static class SafeRoutine
    {
        /// <summary>Runs an enumerator with all enumerators that it returns.</summary>
        /// <param name="work">The work.</param>
        /// <param name="ended">Called once at the end: with null, or with the exception that ended it.</param>
        /// <returns>What StartCoroutine needs.</returns>
        public static IEnumerator Of(IEnumerator work, Action<Exception> ended)
        {
            var open = new Stack<IEnumerator>();
            open.Push(work);
            while (open.Count > 0)
            {
                bool more;
                object item = null;
                try
                {
                    more = open.Peek().MoveNext();
                    item = more ? open.Peek().Current : null;
                }
                catch (Exception error)
                {
                    // The blocks of "using" and "finally" of those that wait further out still have to run.
                    while (open.Count > 0)
                    {
                        (open.Pop() as IDisposable)?.Dispose();
                    }

                    ended(error);
                    yield break;
                }

                if (!more)
                {
                    open.Pop();
                }
                else if (item is IEnumerator inner)
                {
                    open.Push(inner);
                }
                else
                {
                    yield return item;
                }
            }

            ended(null);
        }
    }
}
