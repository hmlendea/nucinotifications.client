using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace NuciNotifications.Client.IntegrationTests
{
    internal sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly object syncRoot = new();
        private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder =
            static (request, cancellationToken) => throw new InvalidOperationException("No stub response configured.");

        private readonly List<CapturedRequest> requests = [];

        public IReadOnlyList<CapturedRequest> Requests
        {
            get
            {
                lock (syncRoot)
                {
                    return requests.ToArray();
                }
            }
        }

        public int CallCount
        {
            get
            {
                lock (syncRoot)
                {
                    return requests.Count;
                }
            }
        }

        public void RespondWith(HttpResponseMessage response)
            => responder = (request, cancellationToken) => Task.FromResult(response);

        public void RespondWithStatus(int statusCode)
            => RespondWith(new HttpResponseMessage((System.Net.HttpStatusCode)statusCode));

        public void RespondWithJson(int statusCode, string json)
        {
            HttpResponseMessage response = new((System.Net.HttpStatusCode)statusCode)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            };

            RespondWith(response);
        }

        public void ThrowOnSend(Exception exception)
            => responder = (request, cancellationToken) => Task.FromException<HttpResponseMessage>(exception);

        public void DelayThenRespond(TimeSpan delay, HttpResponseMessage response)
            => responder = async (request, cancellationToken) =>
            {
                await Task.Delay(delay, cancellationToken);

                return response;
            };

        public async Task<CapturedRequest> WaitForSingleRequestAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                lock (syncRoot)
                {
                    if (requests.Count > 0)
                    {
                        return requests[0];
                    }
                }

                await Task.Delay(10, cancellationToken);
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            Dictionary<string, IEnumerable<string>> headers = new(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, IEnumerable<string>> header in request.Headers)
            {
                headers[header.Key] = header.Value;
            }

            if (request.Content is not null)
            {
                foreach (KeyValuePair<string, IEnumerable<string>> header in request.Content.Headers)
                {
                    headers[header.Key] = header.Value;
                }
            }

            CapturedRequest captured = new()
            {
                Method = request.Method.Method,
                RequestUri = request.RequestUri,
                Headers = headers,
                Body = body
            };

            lock (syncRoot)
            {
                requests.Add(captured);
            }

            return await responder(request, cancellationToken);
        }
    }
}
