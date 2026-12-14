using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Mail;
using System.Threading.Tasks;

using Moq;

using NUnit.Framework;

using NuciAPI.Client;
using NuciAPI.Responses;

using NuciNotifications.Client.Configuration;
using NuciNotifications.Client.Requests;

namespace NuciNotifications.Client.UnitTests
{
    [TestFixture]
    public sealed class NuciNotificationsClientAdditionalTests
    {
        private Mock<INuciApiClient> apiClient = null!;
        private NuciNotificationsSettings settings = null!;
        private NuciNotificationsClient client = null!;

        [SetUp]
        public void SetUp()
        {
            apiClient = new(MockBehavior.Strict);
            settings = new()
            {
                BaseUrl = "https://test.nucilandia.ro",
                ApiKey = "TestPassword!",
                HmacSharedSecretKey = "Test1234!"
            };
            client = new(settings, apiClient.Object);
        }

        [Test]
        public async Task GivenAllFieldsNull_WhenSendingEmailWithAttachments_ThenRecipientIsReportedFirst()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentNullException>(() =>
                client.SendEmail(null, null!, null!, null!, ValidAttachments()));

            Assert.That(exception!.ParamName, Is.EqualTo("recipient"));
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenNullSubjectAndBody_WhenSendingEmailWithAttachments_ThenSubjectIsReportedFirst()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentNullException>(() =>
                client.SendEmail("Solaire of Astora", "solaire@astora.com", null!, null!, ValidAttachments()));

            Assert.That(exception!.ParamName, Is.EqualTo("subject"));
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenNullBody_WhenSendingEmailWithAttachments_ThenBodyIsReported()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentNullException>(() =>
                client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", null!, ValidAttachments()));

            Assert.That(exception!.ParamName, Is.EqualTo("body"));
            apiClient.VerifyNoOtherCalls();
        }

        [TestCase("recipient", "\t")]
        [TestCase("recipient", "\n")]
        [TestCase("recipient", "\u00A0")]
        [TestCase("recipient", " \t ")]
        [TestCase("subject", "\t")]
        [TestCase("subject", "\u00A0")]
        [TestCase("body", "\r\n")]
        [TestCase("body", "\u00A0")]
        public async Task GivenWhitespaceField_WhenSendingEmail_ThenThatFieldIsReportedAndNoRequestIsSent(string field, string value)
        {
            string recipient = field == "recipient" ? value : "solaire@astora.com";
            string subject = field == "subject" ? value : "Praise the Sun!";
            string body = field == "body" ? value : "Solaire";

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
                client.SendEmail(null, recipient, subject, body, null));

            Assert.That(exception!.ParamName, Is.EqualTo(field));
            apiClient.VerifyNoOtherCalls();
        }

        [TestCase("a", "b", "c")]
        [TestCase(" solaire@astora.com ", " Praise the Sun! ", " Solaire ")]
        [TestCase("solaire+1@astora.com", "Praise the Sun! \u2014 twice", "Solaire\nSolaire")]
        public async Task GivenNonWhitespaceFieldsWithPadding_WhenSendingEmail_ThenValuesArePassedVerbatim(string recipient, string subject, string body)
        {
            SetupResponse(new NuciApiSuccessResponse("OK") { Code = "200" });

            await client.SendEmail(null, recipient, subject, body, null);

            apiClient.Verify(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                HttpMethod.Post,
                It.Is<SendEmailRequest>(request =>
                    string.Equals(request.Recipient, recipient) &&
                    string.Equals(request.Subject, subject) &&
                    string.Equals(request.Body, body) &&
                    request.Attachments == null),
                It.IsAny<NuciApiRequestAuthorisationInfo>(),
                "/Email"), Times.Once);
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenInvalidAttachment_WhenSendingEmail_ThenTheExactMessageAndParameterAreReportedAndNoRequestIsSent()
        {
            EmailAttachmentRequest[] attachments =
            [
                new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "../sun.txt", Content = "U29sYWlyZQ==" }
            ];

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
                client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", attachments));

            Assert.That(exception!.Message, Is.EqualTo("Attachments must contain valid file names and Base64 content. (Parameter 'attachments')"));
            Assert.That(exception.ParamName, Is.EqualTo("attachments"));
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenMultipleInvalidAttachments_WhenSendingEmail_ThenNoRequestIsSent()
        {
            EmailAttachmentRequest[] attachments =
            [
                null!,
                new() { FileName = "", Content = "" },
                new() { FileName = "sun.txt", Content = "invalid!" }
            ];

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
                client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", attachments));

            Assert.That(exception!.ParamName, Is.EqualTo("attachments"));
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenThrowingAttachmentEnumerable_WhenSendingEmail_ThenTheOriginalExceptionPropagatesUnwrapped()
        {
            InvalidOperationException expected = new("enumerator boom");

            InvalidOperationException? exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", ThrowingAttachments(expected)));

            Assert.That(exception, Is.SameAs(expected));
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenListAttachments_WhenSendingEmail_ThenTheRequestHoldsACopiedArrayEnumeratedOnce()
        {
            List<EmailAttachmentRequest> attachments =
            [
                new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "sun.bin", Content = "AAECA/7/" }
            ];
            SendEmailRequest? capturedRequest = null;
            apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                    HttpMethod.Post,
                    It.IsAny<SendEmailRequest>(),
                    It.IsAny<NuciApiRequestAuthorisationInfo>(),
                    "/Email"))
                .Callback<HttpMethod, SendEmailRequest, NuciApiRequestAuthorisationInfo, string>((_, request, __, ___) => capturedRequest = request)
                .ReturnsAsync(new NuciApiSuccessResponse("OK") { Code = "200" });

            await client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", attachments);

            Assert.That(capturedRequest, Is.Not.Null);
            Assert.That(ReferenceEquals(capturedRequest!.Attachments, attachments), Is.EqualTo(false));
            Assert.That(capturedRequest.Attachments, Is.EqualTo(attachments.ToArray()));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task GivenOptionalAttachments_WhenSendingEmail_ThenNullAndEmptyFormsStayDistinct(bool hasEmptyArray)
        {
            IEnumerable<EmailAttachmentRequest>? attachments = hasEmptyArray ? [] : null;
            SendEmailRequest? capturedRequest = null;
            apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                    HttpMethod.Post,
                    It.IsAny<SendEmailRequest>(),
                    It.IsAny<NuciApiRequestAuthorisationInfo>(),
                    "/Email"))
                .Callback<HttpMethod, SendEmailRequest, NuciApiRequestAuthorisationInfo, string>((_, request, __, ___) => capturedRequest = request)
                .ReturnsAsync(new NuciApiSuccessResponse("OK") { Code = "200" });

            await client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", attachments);

            Assert.That(capturedRequest, Is.Not.Null);
            if (hasEmptyArray)
            {
                Assert.That(capturedRequest!.Attachments, Is.Not.Null);
                Assert.That(capturedRequest.Attachments, Is.Empty);
            }
            else
            {
                Assert.That(capturedRequest!.Attachments, Is.Null);
            }
        }

        [Test]
        public async Task GivenUnsuccessfulResponseWithoutErrorPayload_WhenSendingEmail_ThenThrowsSmtpExceptionExplainingTheMissingPayload()
        {
            Mock<NuciApiResponse> response = new("weird", "WEIRD_CODE");
            response.SetupGet(value => value.IsSuccessful).Returns(false);
            apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                    HttpMethod.Post,
                    It.IsAny<SendEmailRequest>(),
                    It.IsAny<NuciApiRequestAuthorisationInfo>(),
                    "/Email"))
                .ReturnsAsync(response.Object);

            SmtpException exception = await Assert.ThrowsAsync<SmtpException>(() =>
                client.SendEmail("solaire@astora.com", "Praise the Sun!", "Solaire"));

            Assert.That(exception!.Message, Is.EqualTo("The API returned an unsuccessful response without an error payload."));
            Assert.That(exception.InnerException, Is.Null);
            apiClient.Verify(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                HttpMethod.Post,
                It.IsAny<SendEmailRequest>(),
                It.IsAny<NuciApiRequestAuthorisationInfo>(),
                "/Email"), Times.Once);
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public async Task GivenErrorResponseWithEmptyMessage_WhenSendingEmail_ThenThrowsSmtpExceptionWithEmptyMessage()
        {
            SetupResponse(new NuciApiErrorResponse("", "400"));

            SmtpException exception = await Assert.ThrowsAsync<SmtpException>(() =>
                client.SendEmail("solaire@astora.com", "Praise the Sun!", "Solaire"));

            Assert.That(exception!.Message, Is.Empty);
        }

        [Test]
        public async Task GivenErrorResponseWithMultilineMessage_WhenSendingEmail_ThenTheMessageIsPreservedVerbatim()
        {
            string message = "Invalid recipient\nsecond line \u2014 \u00C9chec \U0001F600";
            SetupResponse(new NuciApiErrorResponse(message, "custom-code"));

            SmtpException exception = await Assert.ThrowsAsync<SmtpException>(() =>
                client.SendEmail("solaire@astora.com", "Praise the Sun!", "Solaire"));

            Assert.That(exception!.Message, Is.EqualTo(message));
        }

        [Test]
        public async Task GivenSuccessResponseWithEmptyMessageAndCode_WhenSendingEmail_ThenNoExceptionIsThrown()
        {
            SetupResponse(new NuciApiSuccessResponse("") { Code = "" });

            await client.SendEmail("solaire@astora.com", "Praise the Sun!", "Solaire");

            apiClient.Verify(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                HttpMethod.Post,
                It.IsAny<SendEmailRequest>(),
                It.IsAny<NuciApiRequestAuthorisationInfo>(),
                "/Email"), Times.Once);
            apiClient.VerifyNoOtherCalls();
        }

        [TestCaseSource(nameof(WrappingExceptionCases))]
        public async Task GivenApiClientThrows_WhenSendingEmail_ThenTheExceptionIsWrappedPreservingTheOriginalAsInner(Exception originalException)
        {
            apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                    HttpMethod.Post,
                    It.IsAny<SendEmailRequest>(),
                    It.IsAny<NuciApiRequestAuthorisationInfo>(),
                    "/Email"))
                .ThrowsAsync(originalException);

            SmtpException exception = await Assert.ThrowsAsync<SmtpException>(() =>
                client.SendEmail(null, "solaire@astora.com", "Praise the Sun!", "Solaire", ValidAttachments()));

            Assert.That(exception!.Message, Is.EqualTo("Error while sending the e-mail notification."));
            Assert.That(exception.InnerException, Is.SameAs(originalException));
            apiClient.Verify(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                HttpMethod.Post,
                It.IsAny<SendEmailRequest>(),
                It.IsAny<NuciApiRequestAuthorisationInfo>(),
                "/Email"), Times.Once);
            apiClient.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenNullSettingsAndNullApiClient_WhenConstructingClient_ThenThrowsNullReferenceException()
        {
            Assert.Throws<NullReferenceException>(() => new NuciNotificationsClient(null!, null));
        }

        [Test]
        public void GivenOmittedApiClient_WhenConstructingClient_ThenCreatesTheDefaultApiClient()
        {
            NuciNotificationsClient created = new(settings);

            Assert.That(created, Is.InstanceOf<INuciNotificationsClient>());
        }

        [Test]
        public async Task GivenSettingsMutatedAfterConstruction_WhenSendingEmail_ThenTheCurrentAuthorisationValuesAreSent()
        {
            NuciApiRequestAuthorisationInfo? capturedAuthorisation = null;
            apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                    HttpMethod.Post,
                    It.IsAny<SendEmailRequest>(),
                    It.IsAny<NuciApiRequestAuthorisationInfo>(),
                    "/Email"))
                .Callback<HttpMethod, SendEmailRequest, NuciApiRequestAuthorisationInfo, string>((_, __, authorisation, ___) => capturedAuthorisation = authorisation)
                .ReturnsAsync(new NuciApiSuccessResponse("OK") { Code = "200" });
            settings.ApiKey = "OtherPassword!";
            settings.HmacSharedSecretKey = "Other1234!";

            await client.SendEmail("solaire@astora.com", "Praise the Sun!", "Solaire");

            Assert.That(capturedAuthorisation, Is.Not.Null);
            Assert.That(capturedAuthorisation!.BearerToken, Is.EqualTo("OtherPassword!"));
            Assert.That(capturedAuthorisation.HmacSharedSecretKey, Is.EqualTo("Other1234!"));
        }

        public static IEnumerable<TestCaseData> WrappingExceptionCases()
        {
            yield return new TestCaseData(new HttpRequestException("Network error"));
            yield return new TestCaseData(new IOException("I/O error"));
            yield return new TestCaseData(new ArgumentException("bad arg"));
            yield return new TestCaseData(new SmtpException("inner smtp"));
            yield return new TestCaseData(new InvalidOperationException("Invalid operation"));
            yield return new TestCaseData(new UnauthorizedAccessException("Denied"));
            yield return new TestCaseData(new NotSupportedException("Unsupported"));
            yield return new TestCaseData(new FormatException("Bad format"));
            yield return new TestCaseData(new TaskCanceledException("Cancelled"));
            yield return new TestCaseData(new Exception("Plain failure"));
        }

        private static IEnumerable<EmailAttachmentRequest> ThrowingAttachments(InvalidOperationException exception)
        {
            yield return new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" };
            throw exception;
        }

        private static EmailAttachmentRequest[] ValidAttachments() =>
        [
            new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" }
        ];

        private void SetupResponse(NuciApiResponse response)
            => apiClient.Setup(transport => transport.SendRequestAsync<SendEmailRequest, NuciApiSuccessResponse>(
                HttpMethod.Post,
                It.IsAny<SendEmailRequest>(),
                It.IsAny<NuciApiRequestAuthorisationInfo>(),
                "/Email")).ReturnsAsync(response);
    }
}
