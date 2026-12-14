using System;
using System.Collections.Generic;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NUnit.Framework;

using NuciNotifications.Client.Configuration;

namespace NuciNotifications.Client.UnitTests
{
    [TestFixture]
    public sealed class ServiceCollectionExtensionsAdditionalTests
    {
        private IServiceCollection services = null!;

        [SetUp]
        public void SetUp()
        {
            services = new ServiceCollection();
        }

        [TestCase("NuciNotificationsSettings:BaseUrl", "https://only-base.example.com")]
        [TestCase("NuciNotificationsSettings:ApiKey", "only-api-key")]
        [TestCase("NuciNotificationsSettings:HmacSharedSecretKey", "only-hmac-secret")]
        public void GivenSingleConfigurationKey_WhenRegisteringSettings_ThenOnlyThatPropertyIsBound(string key, string value)
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?> { [key] = value });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo(key.EndsWith("BaseUrl") ? value : null));
            Assert.That(settings.ApiKey, Is.EqualTo(key.EndsWith("ApiKey") ? value : null));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo(key.EndsWith("HmacSharedSecretKey") ? value : null));
        }

        [TestCase("nucinotificationssettings:baseurl", "https://lower.example.com")]
        [TestCase("NUCINOTIFICATIONSSETTINGS:APIKEY", "upper-api-key")]
        [TestCase("NuciNotificationsSettings:HMACSHAREDSECRETKEY", "upper-hmac-secret")]
        public void GivenDifferentlyCasedConfigurationKeys_WhenRegisteringSettings_ThenValuesAreBoundCaseInsensitively(string key, string value)
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?> { [key] = value });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl ?? settings.ApiKey ?? settings.HmacSharedSecretKey, Is.EqualTo(value));
        }

        [Test]
        public void GivenUnknownConfigurationKeys_WhenRegisteringSettings_ThenTheyAreIgnoredAndKnownKeysAreBound()
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "https://api.example.com",
                ["NuciNotificationsSettings:Unknown"] = "ignored",
                ["Other:BaseUrl"] = "https://other.example.com"
            });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo("https://api.example.com"));
            Assert.That(settings.ApiKey, Is.Null);
            Assert.That(settings.HmacSharedSecretKey, Is.Null);
        }

        [Test]
        public void GivenEmptyStringValues_WhenRegisteringSettings_ThenEmptyStringsAreBoundVerbatim()
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "",
                ["NuciNotificationsSettings:ApiKey"] = "",
                ["NuciNotificationsSettings:HmacSharedSecretKey"] = ""
            });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo(""));
            Assert.That(settings.ApiKey, Is.EqualTo(""));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo(""));
        }

        [Test]
        public void GivenWhitespaceValues_WhenRegisteringSettings_ThenWhitespaceIsBoundVerbatim()
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "  https://api.example.com  ",
                ["NuciNotificationsSettings:ApiKey"] = "\t",
                ["NuciNotificationsSettings:HmacSharedSecretKey"] = " "
            });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo("  https://api.example.com  "));
            Assert.That(settings.ApiKey, Is.EqualTo("\t"));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo(" "));
        }

        [Test]
        public void GivenOverlappingConfigurationSources_WhenRegisteringSettings_ThenTheLaterSourceWins()
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = "https://first.example.com",
                    ["NuciNotificationsSettings:ApiKey"] = "first-key"
                })
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = "https://second.example.com"
                })
                .Build();

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo("https://second.example.com"));
            Assert.That(settings.ApiKey, Is.EqualTo("first-key"));
        }

        [Test]
        public void GivenTwoRegistrationsWithDifferentConfigurations_WhenResolvingSettings_ThenTheLastRegistrationWins()
        {
            IConfiguration first = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "https://first.example.com",
                ["NuciNotificationsSettings:ApiKey"] = "first-key",
                ["NuciNotificationsSettings:HmacSharedSecretKey"] = "first-secret"
            });
            IConfiguration second = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "https://second.example.com",
                ["NuciNotificationsSettings:ApiKey"] = "second-key",
                ["NuciNotificationsSettings:HmacSharedSecretKey"] = "second-secret"
            });

            services.AddNuciNotificationsSettings(first);
            services.AddNuciNotificationsSettings(second);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo("https://second.example.com"));
            Assert.That(settings.ApiKey, Is.EqualTo("second-key"));
            Assert.That(settings.HmacSharedSecretKey, Is.EqualTo("second-secret"));
        }

        [Test]
        public void GivenDoubleUnderscoreKeys_WhenRegisteringSettings_ThenInMemoryKeysAreNotBoundAsTheSection()
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings__BaseUrl"] = "https://api.example.com"
            });

            services.AddNuciNotificationsSettings(configuration);
            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.Null);
        }

        [Test]
        public void GivenNullServicesAndNullConfiguration_WhenRegisteringSettings_ThenANullReferenceExceptionIsRaised()
        {
            IServiceCollection? nullServices = null;

            Assert.Throws<NullReferenceException>(() =>
                nullServices!.AddNuciNotificationsSettings(null!));
        }

        [Test]
        public void GivenRegisteredSettings_WhenResolvingOptionsTwice_ThenTheSameSingletonInstanceIsReturned()
        {
            IConfiguration configuration = BuildConfiguration(new Dictionary<string, string?>
            {
                ["NuciNotificationsSettings:BaseUrl"] = "https://api.example.com"
            });
            services.AddNuciNotificationsSettings(configuration);
            ServiceProvider provider = services.BuildServiceProvider();

            IOptions<NuciNotificationsSettings> firstOptions = provider.GetRequiredService<IOptions<NuciNotificationsSettings>>();
            IOptions<NuciNotificationsSettings> secondOptions = provider.GetRequiredService<IOptions<NuciNotificationsSettings>>();
            NuciNotificationsSettings firstSettings = provider.GetRequiredService<NuciNotificationsSettings>();
            NuciNotificationsSettings secondSettings = provider.GetRequiredService<NuciNotificationsSettings>();

            Assert.That(secondOptions, Is.SameAs(firstOptions));
            Assert.That(secondSettings, Is.SameAs(firstSettings));
            Assert.That(firstSettings, Is.SameAs(firstOptions.Value));
        }

        [Test]
        public void GivenConfigurationValuesChangedAfterRegistration_WhenResolvingSettings_ThenTheSnapshotTakenAtBuildTimeIsUsed()
        {
            Dictionary<string, string?> values = new()
            {
                ["NuciNotificationsSettings:BaseUrl"] = "https://before.example.com"
            };
            services.AddNuciNotificationsSettings(BuildConfiguration(values));
            values["NuciNotificationsSettings:BaseUrl"] = "https://after.example.com";
            values["NuciNotificationsSettings:ApiKey"] = "late-key";

            NuciNotificationsSettings settings = services.BuildServiceProvider().GetRequiredService<NuciNotificationsSettings>();

            Assert.That(settings.BaseUrl, Is.EqualTo("https://before.example.com"));
            Assert.That(settings.ApiKey, Is.Null);
        }

        private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
            => new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
