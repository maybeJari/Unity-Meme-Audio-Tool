using System;

namespace MemeAudio
{
    // A problem to show in the window without filling the Console with a stack trace.
    class UserError : Exception
    {
        public UserError(string message) : base(message) { }
    }
}
