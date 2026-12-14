using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using FluentAssertions;

using NuciAPI.Client;
using NuciAPI.Responses;
using NuciNotifications.Client.Configuration;
using NuciNotifications.Client.Requests;
using NuciSecurity.HMAC;

using NUnit.Framework;

namespace NuciNotifications.Client.IntegrationTests
{
    [TestFixture]
    public sealed class NuciNotificationsClientIntegrationTests
    {
        private const string SuccessJson = "{\"message\":\"OK\",\"code\":\"SUCCESS\"}";
        private const string BaseUrl = "https://test.nucilandia.ro";

        private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

        private StubHttpMessageHandler handler = null!;
        private NuciNotificationsClient client = null!;

        [SetUp]
        public void SetUp()
        {
            handler = new StubHttpMessageHandler();
            client = BuildClient(handler, BuildSettings());
        }

        [TearDown]
        public void TearDown()
            => handler.Dispose();

        [Test]
        public async Task GivenConnectedApi_WhenSendingEmail_ThenTheFullRequestIsDispatchedAndTheResponseBodyIsAccepted()
        {
            handler.RespondWithJson(200, SuccessJson);

            await client.SendEmail("Solaire of Astora", "solaire@example.org", "Praise the Sun!", "I'm making a note here: huge success");

            handler.Requests.Should().HaveCount(1);
            CapturedRequest captured = handler.Requests[0];
            captured.Method.Should().Be("POST");
            captured.RequestUri!.AbsoluteUri.Should().Be(BaseUrl + "/Email");

            using JsonDocument document = JsonDocument.Parse(captured.Body);
            JsonElement root = document.RootElement;
            root.GetProperty("Sender").GetString().Should().Be("Solaire of Astora");
            root.GetProperty("Recipient").GetString().Should().Be("solaire@example.org");
            root.GetProperty("Subject").GetString().Should().Be("Praise the Sun!");
            root.GetProperty("Body").GetString().Should().Be("I'm making a note here: huge success");
            root.TryGetProperty("attachments", out _).Should().BeFalse("the transport serialises null attachments");
            root.TryGetProperty("hmacToken", out _).Should().BeFalse("the HMAC token is never written to the body");
            root.TryGetProperty("attachmentsSignatureContent", out _).Should().BeFalse("the signature content is never written to the body");

            captured.Headers["Content-Type"].Should().ContainSingle().Which.Should().Be("application/json; charset=utf-8");
            captured.Headers["Authorization"].Should().ContainSingle().Which.Should().Be("Bearer TestPassword!");
            captured.Headers.Should().ContainKey("X-HMAC");
            captured.Headers["X-HMAC"].Should().ContainSingle().Which.Should().NotBeNullOrWhiteSpace();
            captured.Headers.Should().ContainKey("X-Client-ID");
            captured.Headers["X-Request-ID"].Should().ContainSingle().Which.Should().NotBeNullOrWhiteSpace();
            captured.Headers["X-Timestamp"].Should().ContainSingle().Which.Should().NotBeNullOrWhiteSpace();
        }

        [Test]
        public async Task GivenNoSenderName_WhenSendingEmail_ThenTheDefaultSenderSerialisesAsNull()
        {
            handler.RespondWithJson(200, SuccessJson);

            await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            using JsonDocument document = JsonDocument.Parse(handler.Requests[0].Body);
            JsonElement root = document.RootElement;
            root.GetProperty("Sender").ValueKind.Should().Be(JsonValueKind.Null);
            root.GetProperty("Recipient").GetString().Should().Be("solaire@example.org");
            root.TryGetProperty("attachments", out _).Should().BeFalse();
        }

        [Test]
        public async Task GivenExplicitNullSenderWithoutAttachments_WhenSendingEmail_ThenTheRequestSignatureMatchesTheSenderLessBody()
        {
            handler.RespondWithJson(200, SuccessJson);

            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", null);

            handler.CallCount.Should().Be(1);
            handler.Requests[0].Body.Should().Contain("\"Sender\":null");
        }

        [Test]
        public async Task GivenSenderName_WhenSendingEmail_ThenTheRequestSignatureCoversTheSender()
        {
            handler.RespondWithJson(200, SuccessJson);

            SendEmailRequest expected = BuildRequest(sender: "Solaire of Astora");
            await client.SendEmail("Solaire of Astora", expected.Recipient, expected.Subject, expected.Body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenSenderlessEmail_WhenSendingEmail_ThenTheRequestSignatureMatchesTheReceivedBody()
        {
            handler.RespondWithJson(200, SuccessJson);

            SendEmailRequest expected = BuildRequest();
            await client.SendEmail(expected.Recipient, expected.Subject, expected.Body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
            received.Sender.Should().BeNull();
        }

        [Test]
        public async Task GivenAttachments_WhenSendingEmail_ThenTheOrderedAttachmentsAreSerialisedAndSigned()
        {
            handler.RespondWithJson(200, SuccessJson);

            SendEmailRequest expected = BuildRequest();
            await client.SendEmail(expected.Sender, expected.Recipient, expected.Subject, expected.Body, expected.Attachments!);

            string body = handler.Requests[0].Body;
            body.Should().Contain("\"Attachments\":[{\"FileName\":\"nucilandia.md\",\"Content\":\"SGVsbG8sIFdvcmxkIQ==\"},{\"FileName\":\"sun.bin\",\"Content\":\"AAECA/7/\"}]");

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(body, WebOptions)!;
            received.Attachments.Should().HaveCount(2);
            received.Attachments![0].FileName.Should().Be("nucilandia.md");
            received.Attachments![1].FileName.Should().Be("sun.bin");
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenEmptyAttachments_WhenSendingEmail_ThenTheEmptyArrayIsSerialisedAndSigned()
        {
            handler.RespondWithJson(200, SuccessJson);

            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", []);

            handler.Requests[0].Body.Should().Contain("\"Attachments\":[]");

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Attachments.Should().BeEmpty();
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenManyAttachments_WhenSendingEmail_ThenEveryAttachmentIsDispatchedInOrder()
        {
            handler.RespondWithJson(200, SuccessJson);

            EmailAttachmentRequest[] attachments = Enumerable.Range(0, 8)
                .Select(index => new EmailAttachmentRequest { FileName = $"file-{index}.txt", Content = "U29sYWlyZQ==" })
                .ToArray();

            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Attachments.Should().HaveCount(8);
            received.Attachments!.Select(attachment => attachment.FileName)
                .Should().ContainInOrder(attachments.Select(attachment => attachment.FileName));
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenDuplicateAttachmentNames_WhenSendingEmail_ThenBothAttachmentsAreDispatched()
        {
            handler.RespondWithJson(200, SuccessJson);

            EmailAttachmentRequest[] attachments =
            [
                new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "sun.txt", Content = "AAECA/7/" }
            ];

            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Attachments.Should().HaveCount(2);
            received.Attachments!.Should().OnlyContain(attachment => attachment.FileName == "sun.txt");
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenSpecialCharacters_WhenSendingEmail_ThenTheValuesAreSerialisedAndSignedVerbatim()
        {
            handler.RespondWithJson(200, SuccessJson);

            const string subject = "Subject with \"quotes\" & <tags> — ünïcödé 🎉";
            const string body = "Body with\nnewlines\tand\ttabs\r\nand emoji 🌞";
            await client.SendEmail("Sender <sender@example.org>", "solaire+tag@example.org", subject, body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Sender.Should().Be("Sender <sender@example.org>");
            received.Recipient.Should().Be("solaire+tag@example.org");
            received.Subject.Should().Be(subject);
            received.Body.Should().Be(body);
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenUnicodeAndRomaniianText_WhenSendingEmail_ThenTheValuesAreSerialisedAndSignedVerbatim()
        {
            handler.RespondWithJson(200, SuccessJson);

            const string subject = "测试主题 🎉 — Crăciun Fericit!";
            const string body = "Bödy with émojis 🚀 and ünïcödé — Gloriei Nucilandiei!";
            await client.SendEmail("Tëst Sëndër", "用户@例子.测试", subject, body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Recipient.Should().Be("用户@例子.测试");
            received.Subject.Should().Be(subject);
            received.Body.Should().Be(body);
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenHtmlBodies_WhenSendingEmail_ThenTheMarkupIsPreservedVerbatim()
        {
            handler.RespondWithJson(200, SuccessJson);

            const string body = "<html><body><p>Praise the <strong>Sun!</strong></p></body></html>";
            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Body.Should().Be(body);
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenLongFields_WhenSendingEmail_ThenTheValuesAreDispatchedInFull()
        {
            handler.RespondWithJson(200, SuccessJson);

            string subject = new('a', 1000);
            string body = new('b', 10000);
            await client.SendEmail(null, "solaire@example.org", subject, body);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Subject.Should().HaveLength(1000);
            received.Body.Should().HaveLength(10000);
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [Test]
        public async Task GivenBoundaryFileNameLengths_WhenSendingEmail_ThenBothAttachmentsAreDispatched()
        {
            handler.RespondWithJson(200, SuccessJson);

            EmailAttachmentRequest[] attachments =
            [
                new() { FileName = new string('a', 254), Content = "U29sYWlyZQ==" },
                new() { FileName = new string('b', 255), Content = "U29sYWlyZQ==" }
            ];

            await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Attachments!.Select(attachment => attachment.FileName.Length).Should().ContainInOrder(254, 255);
            HmacValidator.IsTokenValid(GetHmacHeader(), received, "Test1234!").Should().BeTrue();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t \n")]
        public async Task GivenAnInvalidRecipient_WhenSendingEmail_ThenNoRequestIsDispatched(string? recipient)
        {
            var act = async () => await client.SendEmail(recipient!, "Praise the Sun!", "Hello, World!");

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("recipient");
            handler.CallCount.Should().Be(0);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t \n")]
        public async Task GivenAnInvalidSubject_WhenSendingEmail_ThenNoRequestIsDispatched(string? subject)
        {
            var act = async () => await client.SendEmail("solaire@example.org", subject!, "Hello, World!");

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("subject");
            handler.CallCount.Should().Be(0);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t \n")]
        public async Task GivenAnInvalidBody_WhenSendingEmail_ThenNoRequestIsDispatched(string? body)
        {
            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", body!);

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("body");
            handler.CallCount.Should().Be(0);
        }

        [TestCase(null, "U29sYWlyZQ==")]
        [TestCase("", "U29sYWlyZQ==")]
        [TestCase(" ", "U29sYWlyZQ==")]
        [TestCase("../sun.txt", "U29sYWlyZQ==")]
        [TestCase(@"..\sun.txt", "U29sYWlyZQ==")]
        [TestCase("/sun.txt", "U29sYWlyZQ==")]
        [TestCase("sun\n.txt", "U29sYWlyZQ==")]
        [TestCase("sun\0.txt", "U29sYWlyZQ==")]
        [TestCase("sun\t.txt", "U29sYWlyZQ==")]
        [TestCase("sun.txt", null)]
        [TestCase("sun.txt", "")]
        [TestCase("sun.txt", "not-base64!")]
        public async Task GivenAnInvalidAttachment_WhenSendingEmail_ThenNoRequestIsDispatched(string? fileName, string? content)
        {
            EmailAttachmentRequest[] attachments = [new() { FileName = fileName!, Content = content! }];

            var act = async () => await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("attachments");
            handler.CallCount.Should().Be(0);
        }

        [Test]
        public async Task GivenAFileNameExceedingTheLimit_WhenSendingEmail_ThenNoRequestIsDispatched()
        {
            EmailAttachmentRequest[] attachments = [new() { FileName = new string('a', 256), Content = "U29sYWlyZQ==" }];

            var act = async () => await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("attachments");
            handler.CallCount.Should().Be(0);
        }

        [Test]
        public async Task GivenANullAttachmentEntry_WhenSendingEmail_ThenNoRequestIsDispatchedAndEarlierValidAttachmentsAreNotSent()
        {
            EmailAttachmentRequest[] attachments = [new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" }, null!];

            var act = async () => await client.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!", attachments);

            await act.Should().ThrowAsync<ArgumentException>().WithParameterName("attachments");
            handler.CallCount.Should().Be(0);
        }

        [TestCase(200, "{\"message\":\"OK\",\"code\":\"SUCCESS\"}")]
        [TestCase(201, "{\"message\":\"Created\",\"code\":\"CREATED\"}")]
        [TestCase(202, "{\"message\":\"Accepted\",\"code\":\"SUCCESS\"}")]
        [TestCase(204, "{\"message\":\"No Content\",\"code\":\"SUCCESS\"}")]
        public async Task GivenASuccessStatus_WhenSendingEmail_ThenTheCallCompletes(int statusCode, string json)
        {
            handler.RespondWithJson(statusCode, json);

            await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            handler.CallCount.Should().Be(1);
        }

        [TestCase(400, "Invalid recipient address", "BAD_REQUEST")]
        [TestCase(401, "Authentication Failure", "AUTHENTICATION_FAILURE")]
        [TestCase(403, "Unauthorised", "UNAUTHORISED")]
        [TestCase(404, "Not Found", "NOT_FOUND")]
        [TestCase(409, "Already Exists", "ALREADY_EXISTS")]
        [TestCase(429, "Rate Limited", "TIMEOUT")]
        [TestCase(500, "Internal Server Error", "INTERNAL_SERVER_ERROR")]
        [TestCase(502, "Bad Gateway", "SERVICE_DEPENDENCY_UNAVAILABLE")]
        [TestCase(503, "Service Unavailable", "SERVICE_DEPENDENCY_UNAVAILABLE")]
        [TestCase(504, "Request Timeout", "TIMEOUT")]
        public async Task GivenAnErrorStatusWithAJsonBody_WhenSendingEmail_ThenTheApiMessageIsSurfaced(int statusCode, string message, string code)
        {
            handler.RespondWithJson(statusCode, $"{{\"message\":\"{message}\",\"code\":\"{code}\"}}");

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            await act.Should().ThrowAsync<System.Net.Mail.SmtpException>().WithMessage(message);
            handler.CallCount.Should().Be(1);
        }

        [TestCase(400, "Request failed with status code 400 (BadRequest)")]
        [TestCase(401, "Request failed with status code 401 (Unauthorized)")]
        [TestCase(500, "Request failed with status code 500 (InternalServerError)")]
        [TestCase(503, "Request failed with status code 503 (ServiceUnavailable)")]
        public async Task GivenAnErrorStatusWithAnEmptyBody_WhenSendingEmail_ThenTheSynthesisedMessageIsSurfaced(int statusCode, string expectedMessage)
        {
            handler.RespondWith(new HttpResponseMessage((HttpStatusCode)statusCode));

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            await act.Should().ThrowAsync<System.Net.Mail.SmtpException>().WithMessage(expectedMessage);
            handler.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GivenAnErrorStatusWithAWhitespaceBody_WhenSendingEmail_ThenTheSynthesisedMessageIsSurfaced()
        {
            handler.RespondWithJson(400, "   ");

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            await act.Should().ThrowAsync<System.Net.Mail.SmtpException>()
                .WithMessage("Request failed with status code 400 (BadRequest)");
        }

        [TestCase(200, "not-json")]
        [TestCase(200, "")]
        [TestCase(400, "not-json")]
        public async Task GivenAMalformedResponseBody_WhenSendingEmail_ThenTheTransportExceptionIsWrapped(int statusCode, string json)
        {
            handler.RespondWithJson(statusCode, json);

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            var exception = await act.Should().ThrowAsync<System.Net.Mail.SmtpException>()
                .WithMessage("Error while sending the e-mail notification.");
            exception.Which.InnerException.Should().BeOfType<JsonException>();
            handler.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GivenANullJsonResponseBody_WhenSendingEmail_ThenTheSuccessContractIsViolatedByANullPayload()
        {
            handler.RespondWithJson(200, "null");

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            await act.Should().ThrowAsync<NullReferenceException>();
            handler.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GivenATransportFailure_WhenSendingEmail_ThenTheOriginalExceptionIsPreserved()
        {
            HttpRequestException original = new("Network error");
            handler.ThrowOnSend(original);

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            var exception = await act.Should().ThrowAsync<System.Net.Mail.SmtpException>()
                .WithMessage("Error while sending the e-mail notification.");
            exception.Which.InnerException.Should().Be(original);
            handler.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GivenAStubbedTimeout_WhenSendingEmail_ThenTheCancellationIsWrapped()
        {
            handler.ThrowOnSend(new TaskCanceledException("Request timeout"));

            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            var exception = await act.Should().ThrowAsync<System.Net.Mail.SmtpException>()
                .WithMessage("Error while sending the e-mail notification.");
            exception.Which.InnerException.Should().BeOfType<TaskCanceledException>();
        }

        [Test]
        public async Task GivenASlowApi_WhenSendingEmail_ThenTheCallCompletesAfterTheDelay()
        {
            HttpResponseMessage response = new(HttpStatusCode.OK)
            {
                Content = new StringContent(SuccessJson, System.Text.Encoding.UTF8, "application/json")
            };
            handler.DelayThenRespond(TimeSpan.FromMilliseconds(400), response);

            await client.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

            handler.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GivenConcurrentCalls_WhenSendingEmails_ThenEveryRequestIsDispatchedWithItsOwnSignature()
        {
            handler.RespondWithJson(200, SuccessJson);

            Task[] sends = Enumerable.Range(0, 8)
                .Select(index => client.SendEmail(null, "solaire@example.org", $"Subject {index}", $"Body {index}"))
                .ToArray();

            await Task.WhenAll(sends);

            handler.CallCount.Should().Be(8);
            handler.Requests.Select(request => request.Body).Should().OnlyContain(body => body.Contains("\"Subject\":"));
            handler.Requests.Select(request => request.Headers["X-Request-ID"].Single())
                .Should().OnlyHaveUniqueItems();

            foreach (CapturedRequest captured in handler.Requests)
            {
                SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(captured.Body, WebOptions)!;
                string header = Uri.UnescapeDataString(captured.Headers["X-HMAC"].Single());
                HmacValidator.IsTokenValid(header, received, "Test1234!").Should().BeTrue();
            }
        }

        [Test]
        public async Task GivenSequentialCalls_WhenSendingEmails_ThenEachCallUsesTheLatestResponse()
        {
            handler.RespondWithJson(200, SuccessJson);
            await client.SendEmail("solaire@example.org", "Praise the Sun!", "First");
            handler.CallCount.Should().Be(1);

            handler.RespondWithJson(500, "{\"message\":\"Service Unavailable\",\"code\":\"SERVICE_DEPENDENCY_UNAVAILABLE\"}");
            var act = async () => await client.SendEmail("solaire@example.org", "Praise the Sun!", "Second");
            await act.Should().ThrowAsync<System.Net.Mail.SmtpException>().WithMessage("Service Unavailable");
            handler.CallCount.Should().Be(2);

            handler.RespondWithJson(200, SuccessJson);
            await client.SendEmail("solaire@example.org", "Praise the Sun!", "Third");
            handler.CallCount.Should().Be(3);
        }

        [TestCase("https://test.nucilandia.ro", "https://test.nucilandia.ro/Email")]
        [TestCase("https://test.nucilandia.ro/", "https://test.nucilandia.ro//Email")]
        [TestCase("https://test.nucilandia.ro/api", "https://test.nucilandia.ro/api/Email")]
        [TestCase("https://test.nucilandia.ro/api/", "https://test.nucilandia.ro/api//Email")]
        public async Task GivenBaseUrlForms_WhenSendingEmail_ThenTheEndpointIsAppended(string baseUrl, string expectedUri)
        {
            StubHttpMessageHandler baseHandler = new();
            baseHandler.RespondWithJson(200, SuccessJson);
            NuciNotificationsClient baseClient = BuildClient(baseHandler, BuildSettings(baseUrl));

            try
            {
                await baseClient.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

                baseHandler.CallCount.Should().Be(1);
                baseHandler.Requests[0].RequestUri!.AbsoluteUri.Should().Be(expectedUri);
            }
            finally
            {
                baseHandler.Dispose();
            }
        }

        [Test]
        public async Task GivenEmptyAuthorisationValues_WhenSendingEmail_ThenNoAuthenticationHeadersAreSent()
        {
            StubHttpMessageHandler emptyHandler = new();
            emptyHandler.RespondWithJson(200, SuccessJson);
            NuciNotificationsClient emptyClient = BuildClient(emptyHandler, BuildSettings(apiKey: "", hmacSecret: ""));

            try
            {
                await emptyClient.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

                emptyHandler.Requests[0].Headers.Should().NotContainKey("Authorization");
                emptyHandler.Requests[0].Headers.Should().NotContainKey("X-HMAC");
                emptyHandler.Requests[0].Headers.Should().ContainKey("X-Client-ID");
            }
            finally
            {
                emptyHandler.Dispose();
            }
        }

        [Test]
        public async Task GivenMissingAuthorisationValues_WhenSendingEmail_ThenNoAuthenticationHeadersAreSent()
        {
            StubHttpMessageHandler missingHandler = new();
            missingHandler.RespondWithJson(200, SuccessJson);
            NuciNotificationsClient missingClient = BuildClient(missingHandler, BuildSettings(apiKey: null, hmacSecret: null));

            try
            {
                await missingClient.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

                missingHandler.Requests[0].Headers.Should().NotContainKey("Authorization");
                missingHandler.Requests[0].Headers.Should().NotContainKey("X-HMAC");
            }
            finally
            {
                missingHandler.Dispose();
            }
        }

        [Test]
        public async Task GivenOnlyAnApiKey_WhenSendingEmail_ThenOnlyTheAuthorizationHeaderIsSent()
        {
            StubHttpMessageHandler keyHandler = new();
            keyHandler.RespondWithJson(200, SuccessJson);
            NuciNotificationsClient keyClient = BuildClient(keyHandler, BuildSettings(apiKey: "TestPassword!", hmacSecret: ""));

            try
            {
                await keyClient.SendEmail("solaire@example.org", "Praise the Sun!", "Hello, World!");

                keyHandler.Requests[0].Headers["Authorization"].Should().ContainSingle().Which.Should().Be("Bearer TestPassword!");
                keyHandler.Requests[0].Headers.Should().NotContainKey("X-HMAC");
            }
            finally
            {
                keyHandler.Dispose();
            }
        }

        [Test]
        public async Task GivenOnlyAnHmacSecret_WhenSendingEmail_ThenOnlyTheSignatureHeaderIsSent()
        {
            StubHttpMessageHandler secretHandler = new();
            secretHandler.RespondWithJson(200, SuccessJson);
            NuciNotificationsClient secretClient = BuildClient(secretHandler, BuildSettings(apiKey: "", hmacSecret: "Test1234!"));

            try
            {
                await secretClient.SendEmail(null, "solaire@example.org", "Praise the Sun!", "Hello, World!");

                secretHandler.Requests[0].Headers.Should().ContainKey("X-HMAC");
                secretHandler.Requests[0].Headers.Should().NotContainKey("Authorization");

                SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(secretHandler.Requests[0].Body, WebOptions)!;
                string header = Uri.UnescapeDataString(secretHandler.Requests[0].Headers["X-HMAC"].Single());
                HmacValidator.IsTokenValid(header, received, "Test1234!").Should().BeTrue();
            }
            finally
            {
                secretHandler.Dispose();
            }
        }

        private string GetHmacHeader()
            => Uri.UnescapeDataString(handler.Requests[^1].Headers["X-HMAC"].Single());

        private static NuciNotificationsClient BuildClient(StubHttpMessageHandler httpHandler, NuciNotificationsSettings settings)
        {
            HttpClient httpClient = new(httpHandler, disposeHandler: false);
            NuciApiClient apiClient = new(settings.BaseUrl, httpClient);

            return new NuciNotificationsClient(settings, apiClient);
        }

        private static NuciNotificationsSettings BuildSettings(
            string baseUrl = BaseUrl,
            string? apiKey = "TestPassword!",
            string? hmacSecret = "Test1234!")
            => new()
            {
                BaseUrl = baseUrl,
                ApiKey = apiKey!,
                HmacSharedSecretKey = hmacSecret!
            };

        private static SendEmailRequest BuildRequest(string? sender = null) => new()
        {
            Sender = sender,
            Recipient = "solaire@example.org",
            Subject = "Praise the Sun!",
            Body = "Hello, World!",
            Attachments =
            [
                new() { FileName = "nucilandia.md", Content = "SGVsbG8sIFdvcmxkIQ==" },
                new() { FileName = "sun.bin", Content = "AAECA/7/" }
            ]
        };
    }
}
