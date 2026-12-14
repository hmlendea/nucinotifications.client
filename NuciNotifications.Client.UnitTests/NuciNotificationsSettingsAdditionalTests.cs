using NUnit.Framework;

using NuciNotifications.Client.Configuration;

namespace NuciNotifications.Client.UnitTests
{
    [TestFixture]
    public sealed class NuciNotificationsSettingsAdditionalTests
    {
        [Test]
        public void GivenTwoInstances_WhenMutatingOne_ThenTheOtherIsUnaffected()
        {
            NuciNotificationsSettings first = new()
            {
                BaseUrl = "https://first.example.com",
                ApiKey = "first-key",
                HmacSharedSecretKey = "first-secret"
            };
            NuciNotificationsSettings second = new()
            {
                BaseUrl = "https://second.example.com",
                ApiKey = "second-key",
                HmacSharedSecretKey = "second-secret"
            };

            first.BaseUrl = "https://changed.example.com";
            first.ApiKey = "changed-key";
            first.HmacSharedSecretKey = "changed-secret";

            Assert.That(second.BaseUrl, Is.EqualTo("https://second.example.com"));
            Assert.That(second.ApiKey, Is.EqualTo("second-key"));
            Assert.That(second.HmacSharedSecretKey, Is.EqualTo("second-secret"));
        }

        [Test]
        public void GivenPartialObjectInitializer_WhenCreatingInstance_ThenUnsetPropertiesRemainNull()
        {
            NuciNotificationsSettings settings = new() { ApiKey = "only-key" };

            Assert.That(settings.ApiKey, Is.EqualTo("only-key"));
            Assert.That(settings.BaseUrl, Is.Null);
            Assert.That(settings.HmacSharedSecretKey, Is.Null);
        }

        [TestCase("BaseUrl")]
        [TestCase("ApiKey")]
        [TestCase("HmacSharedSecretKey")]
        public void GivenPropertyName_WhenAssigningThenClearingIt_ThenOnlyThatPropertyChanges(string propertyName)
        {
            NuciNotificationsSettings settings = new()
            {
                BaseUrl = "https://api.example.com",
                ApiKey = "test-api-key",
                HmacSharedSecretKey = "test-hmac-secret"
            };

            switch (propertyName)
            {
                case "BaseUrl":
                    settings.BaseUrl = null!;
                    break;
                case "ApiKey":
                    settings.ApiKey = null!;
                    break;
                case "HmacSharedSecretKey":
                    settings.HmacSharedSecretKey = null!;
                    break;
            }

            Assert.That(settings.BaseUrl, Is.EqualTo(propertyName == "BaseUrl" ? null : "https://api.example.com"));
            Assert.That(settings.ApiKey, Is.EqualTo(propertyName == "ApiKey" ? null : "test-api-key"));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo(propertyName == "HmacSharedSecretKey" ? null : "test-hmac-secret"));
        }

        [TestCase("https://api.example.com:8080/v1?region=example&version=2#frag")]
        [TestCase("http://test.nucilandia.ro")]
        [TestCase("not a url at all")]
        public void GivenUnusualBaseUrl_WhenAssigning_ThenTheValueIsStoredVerbatimWithoutValidation(string baseUrl)
        {
            NuciNotificationsSettings settings = new() { BaseUrl = baseUrl };

            Assert.That(settings.BaseUrl, Is.EqualTo(baseUrl));
        }

        [TestCase("key with spaces and \u00E9mojis \U0001F600")]
        [TestCase("a")]
        [TestCase("line1\nline2")]
        public void GivenUnusualSecret_WhenAssigning_ThenTheValueIsStoredVerbatimWithoutValidation(string secret)
        {
            NuciNotificationsSettings settings = new() { ApiKey = secret, HmacSharedSecretKey = secret };

            Assert.That(settings.ApiKey, Is.EqualTo(secret));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo(secret));
        }
    }
}
