using System.Collections.Generic;

namespace RistoranteRumble
{
    /// <summary>What a view shows at the moment, so a value that comes every frame only builds a text when it is new.</summary>
    public struct Shown<T>
    {
        private T value;
        private bool isSet;

        /// <summary>True when this is another value than the last time, and always the first time.</summary>
        public bool Changes(T next)
        {
            if (isSet && EqualityComparer<T>.Default.Equals(value, next)) return false;

            value = next;
            isSet = true;
            return true;
        }
    }
}
