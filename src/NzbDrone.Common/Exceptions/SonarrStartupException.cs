using System;

namespace NzbDrone.Common.Exceptions
{
    public class FeelarrStartupException : NzbDroneException
    {
        public FeelarrStartupException(string message, params object[] args)
            : base("Feelarr failed to start: " + string.Format(message, args))
        {
        }

        public FeelarrStartupException(string message)
            : base("Feelarr failed to start: " + message)
        {
        }

        public FeelarrStartupException()
            : base("Feelarr failed to start")
        {
        }

        public FeelarrStartupException(Exception innerException, string message, params object[] args)
            : base("Feelarr failed to start: " + string.Format(message, args), innerException)
        {
        }

        public FeelarrStartupException(Exception innerException, string message)
            : base("Feelarr failed to start: " + message, innerException)
        {
        }

        public FeelarrStartupException(Exception innerException)
            : base("Feelarr failed to start: " + innerException.Message)
        {
        }
    }
}
