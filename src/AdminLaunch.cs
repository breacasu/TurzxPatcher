using System.Collections.Generic;
using System.Linq;

namespace TurzxPatcher
{
    internal static class AdminLaunch
    {
        internal static string BuildArguments(IEnumerable<string> args)
        {
            return string.Join(" ", args.Select(arg =>
                arg.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0
                    ? '"' + arg.Replace("\"", "\\\"") + '"'
                    : arg));
        }
    }
}
