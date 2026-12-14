using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;

using NUnit.Framework;

using NuciSecurity.HMAC;

using NuciNotifications.Client.Requests;

namespace NuciNotifications.Client.UnitTests
{
    [TestFixture]
    public sealed class SendEmailRequestAdditionalTests
    {
        [Test]
        public void GivenDefaultInstance_WhenReadingAttachmentState_ThenAttachmentsAreAbsentAndSignatureIsEmpty()
        {
            SendEmailRequest request = new();

            Assert.That(request.Attachments, Is.Null);
            Assert.That(request.AttachmentsSignatureContent, Is.Empty);
        }

        [Test]
        public void GivenAttachmentsCleared_WhenReadingSignature_ThenSignatureReturnsToEmpty()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = null;

            Assert.That(request.AttachmentsSignatureContent, Is.Empty);
        }

        [Test]
        public void GivenSingleAttachment_WhenReadingSignature_ThenExactJsonContentIsReturned()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = [new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" }];

            Assert.That(request.AttachmentsSignatureContent, Is.EqualTo("[{\"fileName\":\"sun.txt\",\"content\":\"U29sYWlyZQ==\"}]"));
        }

        [Test]
        public void GivenAttachmentRequiringJsonEscaping_WhenReadingSignature_ThenJsonEscapesAreAppliedAndOrderIsKept()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = [new() { FileName = "my \"sun\".txt", Content = "AB+/" }];

            Assert.That(request.AttachmentsSignatureContent, Is.EqualTo("[{\"fileName\":\"my \\u0022sun\\u0022.txt\",\"content\":\"AB\\u002B/\"}]"));
            Assert.That(request.AttachmentsSignatureContent, Does.Not.Contain("\\\"sun\\\""));
        }

        [Test]
        public void GivenAttachmentMutatedAfterRead_WhenReadingSignatureAgain_ThenTheNewContentIsReflected()
        {
            SendEmailRequest request = BuildRequest();
            string firstRead = request.AttachmentsSignatureContent;
            request.Attachments![0].Content = "AAECA/7/";

            Assert.That(firstRead, Does.Contain("U29sYWlyZQ=="));
            Assert.That(request.AttachmentsSignatureContent, Does.Contain("AAECA/7/"));
            Assert.That(request.AttachmentsSignatureContent, Is.Not.EqualTo(firstRead));
        }

        [Test]
        public void GivenAttachments_WhenReadingSignatureRepeatedly_ThenTheResultIsDeterministicAndOrderIsPreserved()
        {
            SendEmailRequest request = BuildRequest();

            Assert.That(request.AttachmentsSignatureContent, Is.EqualTo(request.AttachmentsSignatureContent));
            Assert.That(request.AttachmentsSignatureContent,
                Is.EqualTo("[{\"fileName\":\"sun.txt\",\"content\":\"U29sYWlyZQ==\"},{\"fileName\":\"sun.bin\",\"content\":\"AAECA/7/\"}]"));
        }

        [Test]
        public void GivenNullValidationContext_WhenValidatingDirectly_ThenTheContextIsNotRequired()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = [new() { FileName = "../sun.txt", Content = "invalid!" }];

            List<ValidationResult> results = request.Validate(null!).ToList();

            Assert.That(results, Has.Count.GreaterThan(0));
            Assert.That(results.All(result => result.MemberNames!.Contains(nameof(SendEmailRequest.Attachments))), Is.EqualTo(true));
        }

        [Test]
        public void GivenMixedAttachments_WhenValidatingDirectly_ThenEveryProblemIsReportedInOrderUnderAttachments()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments =
            [
                null!,
                new() { FileName = "../sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "sun.txt", Content = "invalid!" },
                new() { FileName = "a/b.txt", Content = "invalid!" }
            ];

            List<ValidationResult> results = request.Validate(new(request)).ToList();

            Assert.That(results, Has.Count.EqualTo(5));
            Assert.That(results[0].ErrorMessage, Is.EqualTo("Attachments must not contain null entries."));
            Assert.That(results.All(result => result.MemberNames!.Contains(nameof(SendEmailRequest.Attachments))), Is.EqualTo(true));
            Assert.That(results.Skip(1).All(result => result.ErrorMessage != "Attachments must not contain null entries."), Is.EqualTo(true));
        }

        [Test]
        public void GivenValidAttachments_WhenValidatingDirectly_ThenNoResultsAreReturned()
        {
            SendEmailRequest request = BuildRequest();

            Assert.That(request.Validate(new(request)), Is.Empty);
        }

        [Test]
        public void GivenEmptyAttachments_WhenValidatingDirectly_ThenNoResultsAreReturned()
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = [];

            Assert.That(request.Validate(new(request)), Is.Empty);
        }

        [Test]
        public void GivenValidationResultObtainedBeforeMutation_WhenEnumeratedAfterMutation_ThenTheNewStateIsValidated()
        {
            SendEmailRequest request = BuildRequest();
            IEnumerable<ValidationResult> results = request.Validate(new(request));
            request.Attachments = [null!];

            List<ValidationResult> materialised = results.ToList();

            Assert.That(materialised, Has.Count.EqualTo(1));
            Assert.That(materialised[0].ErrorMessage, Is.EqualTo("Attachments must not contain null entries."));
        }

        [Test]
        public void GivenAttachments_WhenValidating_ThenTheAttachmentsAreNotMutated()
        {
            SendEmailRequest request = BuildRequest();
            string signatureBefore = request.AttachmentsSignatureContent;

            Validator.TryValidateObject(request, new(request), [], true);

            Assert.That(request.Attachments, Is.Not.Null);
            Assert.That(request.AttachmentsSignatureContent, Is.EqualTo(signatureBefore));
            Assert.That(request.Attachments![0].FileName, Is.EqualTo("sun.txt"));
            Assert.That(request.Attachments[1].Content, Is.EqualTo("AAECA/7/"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("Solaire of Astora")]
        public void GivenSenderValue_WhenValidating_ThenSenderNeverAffectsValidity(string? sender)
        {
            SendEmailRequest request = new()
            {
                Sender = sender,
                Recipient = "solaire@astora.com",
                Subject = "Praise the Sun!",
                Body = "Solaire"
            };

            Assert.That(Validator.TryValidateObject(request, new(request), [], true), Is.EqualTo(true));
        }

        [TestCase("Recipient", "\t")]
        [TestCase("Subject", "\n")]
        [TestCase("Body", " \t ")]
        public void GivenWhitespaceRequiredField_WhenValidating_ThenThatFieldIsReported(string field, string value)
        {
            SendEmailRequest request = new()
            {
                Recipient = field == "Recipient" ? value : "solaire@astora.com",
                Subject = field == "Subject" ? value : "Praise the Sun!",
                Body = field == "Body" ? value : "Solaire"
            };
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(request, new(request), results, true);

            Assert.That(isValid, Is.EqualTo(false));
            Assert.That(results, Has.Some.Matches<ValidationResult>(result => result.MemberNames!.Contains(field)));
        }

        [Test]
        public void GivenPopulatedRequest_WhenSerialisingAndDeserialising_ThenAllFieldsRoundTrip()
        {
            SendEmailRequest request = BuildRequest();
            request.Sender = "Solaire of Astora";

            string json = JsonSerializer.Serialize(request, JsonSerializerOptions.Web);
            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(json, JsonSerializerOptions.Web)!;

            Assert.That(received.Sender, Is.EqualTo(request.Sender));
            Assert.That(received.Recipient, Is.EqualTo(request.Recipient));
            Assert.That(received.Subject, Is.EqualTo(request.Subject));
            Assert.That(received.Body, Is.EqualTo(request.Body));
            Assert.That(received.Attachments!.Select(a => a.FileName), Is.EqualTo(request.Attachments!.Select(a => a.FileName)));
            Assert.That(received.Attachments.Select(a => a.Content), Is.EqualTo(request.Attachments.Select(a => a.Content)));
            Assert.That(received.AttachmentsSignatureContent, Is.EqualTo(request.AttachmentsSignatureContent));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GivenAttachmentForm_WhenSerialising_ThenNullAndEmptyArraysRoundTripDistinctly(bool isEmpty)
        {
            SendEmailRequest request = BuildRequest();
            request.Attachments = isEmpty ? [] : null;

            string json = JsonSerializer.Serialize(request, JsonSerializerOptions.Web);
            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(json, JsonSerializerOptions.Web)!;

            Assert.That(json, Does.Contain(isEmpty ? "\"attachments\":[]" : "\"attachments\":null"));
            if (isEmpty)
            {
                Assert.That(received.Attachments, Is.Not.Null);
                Assert.That(received.Attachments, Is.Empty);
            }
            else
            {
                Assert.That(received.Attachments, Is.Null);
            }
        }

        [Test]
        public void GivenJsonWithUnknownAndUppercaseProperties_WhenDeserialising_ThenKnownFieldsAreBoundAndUnknownOnesIgnored()
        {
            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(
                "{\"unknown\":42,\"RECIPIENT\":\"solaire@astora.com\",\"Subject\":\"Praise the Sun!\",\"BODY\":\"Solaire\",\"sender\":null}",
                JsonSerializerOptions.Web)!;

            Assert.That(received.Recipient, Is.EqualTo("solaire@astora.com"));
            Assert.That(received.Subject, Is.EqualTo("Praise the Sun!"));
            Assert.That(received.Body, Is.EqualTo("Solaire"));
            Assert.That(received.Sender, Is.Null);
            Assert.That(Validator.TryValidateObject(received, new(received), [], true), Is.EqualTo(true));
        }

        [Test]
        public void GivenEqualRequests_WhenSigning_ThenTokensAreEqualAcrossInstances()
        {
            SendEmailRequest request = BuildRequest();
            SendEmailRequest copy = BuildRequest();

            Assert.That(HmacEncoder.GenerateToken(copy, "Test1234!"), Is.EqualTo(HmacEncoder.GenerateToken(request, "Test1234!")));
        }

        [TestCase("sender")]
        [TestCase("recipient")]
        [TestCase("subject")]
        [TestCase("body")]
        public void GivenSignedRequest_WhenChangingASignedField_ThenTheTokenNoLongerValidates(string field)
        {
            SendEmailRequest request = BuildRequest();
            string token = HmacEncoder.GenerateToken(request, "Test1234!");

            switch (field)
            {
                case "sender":
                    request.Sender = "Solaire of Astora";
                    break;
                case "recipient":
                    request.Recipient = "other@astora.com";
                    break;
                case "subject":
                    request.Subject = "Changed";
                    break;
                case "body":
                    request.Body = "Changed";
                    break;
            }

            Assert.That(HmacValidator.IsTokenValid(token, request, "Test1234!"), Is.EqualTo(false));
        }

        [Test]
        public void GivenSignedRequest_WhenValidatingWithADifferentSecret_ThenTheTokenDoesNotValidate()
        {
            SendEmailRequest request = BuildRequest();
            string token = HmacEncoder.GenerateToken(request, "Test1234!");

            Assert.That(HmacValidator.IsTokenValid(token, request, "Other1234!"), Is.EqualTo(false));
            Assert.That(HmacValidator.IsTokenValid(token, request, "Test1234!"), Is.EqualTo(true));
        }

        [Test]
        public void GivenNullVersusEmptySender_WhenSigning_ThenTheTokensDiffer()
        {
            SendEmailRequest nullSender = BuildRequest();
            SendEmailRequest emptySender = BuildRequest();
            emptySender.Sender = "";
            string nullToken = HmacEncoder.GenerateToken(nullSender, "Test1234!");

            Assert.That(HmacEncoder.GenerateToken(emptySender, "Test1234!"), Is.Not.EqualTo(nullToken));
            Assert.That(HmacValidator.IsTokenValid(nullToken, emptySender, "Test1234!"), Is.EqualTo(false));
        }

        private static SendEmailRequest BuildRequest() => new()
        {
            Recipient = "solaire@astora.com",
            Subject = "Praise the Sun!",
            Body = "Solaire",
            Attachments =
            [
                new() { FileName = "sun.txt", Content = "U29sYWlyZQ==" },
                new() { FileName = "sun.bin", Content = "AAECA/7/" }
            ]
        };
    }
}
