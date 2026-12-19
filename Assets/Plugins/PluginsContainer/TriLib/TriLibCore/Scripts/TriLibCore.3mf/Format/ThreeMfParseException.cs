using System;

namespace TriLibCore.ThreeMf
{

    public class ThreeMfParseException : Exception
    {
        public ThreeMfParseException(string message)
            : base(message)
        {
        }

        public ThreeMfParseException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }
}
