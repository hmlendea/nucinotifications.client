using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using NUnit.Framework;

using NuciNotifications.Client.Requests;

namespace NuciNotifications.Client.UnitTests
{
    [TestFixture]
    public sealed class EmailAttachmentRequestTests
    {
        [Test]
        public void GivenDefaultInstance_WhenReadingProperties_ThenBothFieldsAreNull()
        {
            EmailAttachmentRequest attachment = new();

            Assert.That(attachment.FileName, Is.Null);
            Assert.That(attachment.Content, Is.Null);
        }

        [TestCase("sun.txt", true)]
        [TestCase("my file.txt", true)]
        [TestCase(" sun.txt", true)]
        [TestCase("sun.txt ", true)]
        [TestCase(".hidden", true)]
        [TestCase("sun.", true)]
        [TestCase("a..b", true)]
        [TestCase("...", true)]
        [TestCase("x", true)]
        [TestCase("r\u00E9sum\u00E9 \u2014 Copie.pdf", true)]
        [TestCase("sun\u2600.txt", true)]
        [TestCase("O'Brien (1) [copy].txt", true)]
        [TestCase("a+b-c_d.txt", true)]
        [TestCase("sun\u00A0.txt", true)]
        [TestCase("name\"quote.txt", true)]
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase(" ", false)]
        [TestCase("a/b.txt", false)]
        [TestCase("a\\b.txt", false)]
        [TestCase("/sun.txt", false)]
        [TestCase("..\\sun.txt", false)]
        [TestCase("a\tb.txt", false)]
        [TestCase("a\nb.txt", false)]
        [TestCase("a\rb.txt", false)]
        [TestCase("a\0b.txt", false)]
        [TestCase("a\u001Fb.txt", false)]
        [TestCase("a\u007Fb.txt", false)]
        [TestCase("a\u0085b.txt", false)]
        public void GivenFileName_WhenValidating_ThenSeparatorsAndControlCharactersAreRejected(string? fileName, bool isExpectedToBeValid)
        {
            EmailAttachmentRequest attachment = new() { FileName = fileName!, Content = "U29sYWlyZQ==" };
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(attachment, new(attachment), results, true);

            Assert.That(isValid, Is.EqualTo(isExpectedToBeValid));
            Assert.That(results.All(result => result.MemberNames!.Contains(nameof(attachment.FileName)) || !isExpectedToBeValid), Is.EqualTo(true));
        }

        [TestCase("U29sYWlyZQ==", true)]
        [TestCase("QQ==", true)]
        [TestCase("QUE=", true)]
        [TestCase("AAAA", true)]
        [TestCase("AB+/", true)]
        [TestCase("AAECA/7/", true)]
        [TestCase("AAAAAAAAAAAAAAAAAAAA", true)]
        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("not base64!", false)]
        [TestCase("AAA", false)]
        [TestCase("AA", false)]
        [TestCase("A", false)]
        [TestCase("AAAAA", false)]
        [TestCase("QQ==QQ==", false)]
        [TestCase("====", false)]
        [TestCase("AB=C", false)]
        [TestCase("AA-A", false)]
        [TestCase("AA_A", false)]
        [TestCase("AA\nAA", true)]
        [TestCase("U29sYWlyZQ==\n", true)]
        [TestCase("AA A", false)]
        [TestCase("\u00E9\u00E9\u00E9\u00E9", false)]
        public void GivenContent_WhenValidating_ThenOnlyWellFormedBase64IsAccepted(string? content, bool isExpectedToBeValid)
        {
            EmailAttachmentRequest attachment = new() { FileName = "sun.txt", Content = content! };
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(attachment, new(attachment), results, true);

            Assert.That(isValid, Is.EqualTo(isExpectedToBeValid));
            Assert.That(results.All(result => result.MemberNames!.Contains(nameof(attachment.Content)) || !isExpectedToBeValid), Is.EqualTo(true));
        }

        [TestCase(254, true)]
        [TestCase(255, true)]
        [TestCase(256, false)]
        [TestCase(257, false)]
        public void GivenAsciiFileNameLength_WhenValidating_ThenThe255CharacterLimitIsEnforced(int length, bool isExpectedToBeValid)
        {
            EmailAttachmentRequest attachment = new()
            {
                FileName = new string('a', length),
                Content = "U29sYWlyZQ=="
            };

            Assert.That(Validator.TryValidateObject(attachment, new(attachment), [], true), Is.EqualTo(isExpectedToBeValid));
        }

        [TestCase(255, true)]
        [TestCase(256, false)]
        public void GivenMultibyteFileNameLength_WhenValidating_ThenTheLimitCountsCharactersNotBytes(int length, bool isExpectedToBeValid)
        {
            EmailAttachmentRequest attachment = new()
            {
                FileName = new string('\u00E9', length),
                Content = "U29sYWlyZQ=="
            };

            Assert.That(Validator.TryValidateObject(attachment, new(attachment), [], true), Is.EqualTo(isExpectedToBeValid));
        }

        [Test]
        public void GivenBothFieldsInvalid_WhenValidating_ThenBothMembersAreReported()
        {
            EmailAttachmentRequest attachment = new() { FileName = "../sun.txt", Content = "invalid!" };
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(attachment, new(attachment), results, true);

            Assert.That(isValid, Is.EqualTo(false));
            Assert.That(results.SelectMany(result => result.MemberNames!), Is.EquivalentTo(new[] { "FileName", "Content" }));
        }

        [Test]
        public void GivenBothFieldsNull_WhenValidating_ThenBothMembersAreReported()
        {
            EmailAttachmentRequest attachment = new();
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(attachment, new(attachment), results, true);

            Assert.That(isValid, Is.EqualTo(false));
            Assert.That(results.SelectMany(result => result.MemberNames!), Is.EquivalentTo(new[] { "FileName", "Content" }));
        }

        [Test]
        public void GivenLargeContent_WhenValidating_ThenValidBase64OfAnySizeIsAccepted()
        {
            EmailAttachmentRequest attachment = new()
            {
                FileName = "sun.bin",
                Content = new string('A', 10000)
            };

            Assert.That(Validator.TryValidateObject(attachment, new(attachment), [], true), Is.EqualTo(true));
        }

        [Test]
        public void GivenValidAttachment_WhenValidatingWithoutAllProperties_ThenRequiredChecksStillApply()
        {
            EmailAttachmentRequest attachment = new() { FileName = null!, Content = "U29sYWlyZQ==" };
            // null! intentionally exercises the [Required] guard.
            List<ValidationResult> results = [];

            bool isValid = Validator.TryValidateObject(attachment, new(attachment), results, false);

            Assert.That(isValid, Is.EqualTo(false));
            Assert.That(results, Has.Some.Matches<ValidationResult>(result => result.MemberNames!.Contains("FileName")));
        }
    }
}
