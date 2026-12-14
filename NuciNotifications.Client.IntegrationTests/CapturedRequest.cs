using System;
using System.Collections.Generic;

namespace NuciNotifications.Client.IntegrationTests
{
    internal sealed class CapturedRequest
    {
        public required string Method { get; init; }

        public required Uri? RequestUri { get; init; }

        public required IReadOnlyDictionary<string, IEnumerable<string>> Headers { get; init; }

        public required string Body { get; init; }
    }
}
