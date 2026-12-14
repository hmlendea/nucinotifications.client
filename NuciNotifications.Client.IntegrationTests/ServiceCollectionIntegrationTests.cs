using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using FluentAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NuciAPI.Client;
using NuciNotifications.Client.Configuration;
using NuciNotifications.Client.Requests;

using NUnit.Framework;

namespace NuciNotifications.Client.IntegrationTests
{
    [TestFixture]
    public sealed class ServiceCollectionIntegrationTests
    {
        private const string SuccessJson = "{\"message\":\"OK\",\"code\":\"SUCCESS\"}";
        private const string BaseUrl = "https://test.nucilandia.ro";

        private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

        private IServiceCollection services = null!;
        private ServiceProvider provider = null!;

        [SetUp]
        public void SetUp()
        {
            services = new ServiceCollection();
            services.AddNuciNotificationsSettings(BuildConfiguration());
            provider = services.BuildServiceProvider();
        }

        [TearDown]
        public void TearDown()
            => provider.Dispose();

        [Test]
        public void GivenConfigurationRegistrations_WhenResolving_ThenTheDocumentedValuesAreBoundAcrossThePipeline()
        {
            NuciNotificationsSettings settings = provider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be(BaseUrl);
            settings.ApiKey.Should().Be("TestPassword!");
            settings.HmacSharedSecretKey.Should().Be("Test1234!");
        }

        [Test]
        public void GivenConfigurationRegistrations_WhenResolving_ThenTheOptionsValueAndSingletonAreTheSameInstance()
        {
            IOptions<NuciNotificationsSettings> options = provider.GetRequiredService<IOptions<NuciNotificationsSettings>>();
            NuciNotificationsSettings settings = provider.GetRequiredService<NuciNotificationsSettings>();

            settings.Should().BeSameAs(options.Value);
        }

        [Test]
        public void GivenConfigurationRegistrations_WhenResolvingAcrossScopes_ThenTheSettingsSingletonIsShared()
        {
            NuciNotificationsSettings first = provider.CreateScope().ServiceProvider
                .GetRequiredService<NuciNotificationsSettings>();
            NuciNotificationsSettings second = provider.CreateScope().ServiceProvider
                .GetRequiredService<NuciNotificationsSettings>();

            first.Should().BeSameAs(second);
        }

        [Test]
        public void GivenRegistrationsAppliedTwice_WhenResolving_ThenTheSettingsRemainConsistent()
        {
            services.AddNuciNotificationsSettings(BuildConfiguration());

            using ServiceProvider duplicateProvider = services.BuildServiceProvider();
            NuciNotificationsSettings settings = duplicateProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be(BaseUrl);
            settings.ApiKey.Should().Be("TestPassword!");
        }

        [Test]
        public void GivenAnEmptyConfiguration_WhenResolving_ThenTheSettingsAreUnbound()
        {
            using ServiceProvider emptyProvider = BuildProvider(new ConfigurationBuilder().Build());

            NuciNotificationsSettings settings = emptyProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().BeNull();
            settings.ApiKey.Should().BeNull();
            settings.HmacSharedSecretKey.Should().BeNull();
        }

        [Test]
        public void GivenAPartialConfiguration_WhenResolving_ThenOnlyTheProvidedValuesAreBound()
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = BaseUrl
                })
                .Build();

            using ServiceProvider partialProvider = BuildProvider(configuration);
            NuciNotificationsSettings settings = partialProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be(BaseUrl);
            settings.ApiKey.Should().BeNull();
            settings.HmacSharedSecretKey.Should().BeNull();
        }

        [Test]
        public void GivenLowercaseConfigurationKeys_WhenResolving_ThenTheValuesAreBoundCaseInsensitively()
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["nucinotificationssettings:baseurl"] = BaseUrl,
                    ["nucinotificationssettings:apikey"] = "TestPassword!",
                    ["nucinotificationssettings:hmacsharedsecretkey"] = "Test1234!"
                })
                .Build();

            using ServiceProvider caseProvider = BuildProvider(configuration);
            NuciNotificationsSettings settings = caseProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be(BaseUrl);
            settings.ApiKey.Should().Be("TestPassword!");
            settings.HmacSharedSecretKey.Should().Be("Test1234!");
        }

        [Test]
        public void GivenUnknownConfigurationKeys_WhenResolving_ThenTheDocumentedValuesAreBound()
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = BaseUrl,
                    ["NuciNotificationsSettings:ApiKey"] = "TestPassword!",
                    ["NuciNotificationsSettings:HmacSharedSecretKey"] = "Test1234!",
                    ["NuciNotificationsSettings:UnknownKey"] = "ignored"
                })
                .Build();

            using ServiceProvider unknownProvider = BuildProvider(configuration);
            NuciNotificationsSettings settings = unknownProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be(BaseUrl);
            settings.HmacSharedSecretKey.Should().Be("Test1234!");
        }

        [Test]
        public void GivenSpecialCharactersInConfiguration_WhenResolving_ThenTheValuesAreBoundVerbatim()
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = "https://test.nucilandia.ro:8080/api",
                    ["NuciNotificationsSettings:ApiKey"] = "key-with_special.chars!",
                    ["NuciNotificationsSettings:HmacSharedSecretKey"] = "secret+with=special&chars"
                })
                .Build();

            using ServiceProvider specialProvider = BuildProvider(configuration);
            NuciNotificationsSettings settings = specialProvider.GetRequiredService<NuciNotificationsSettings>();

            settings.BaseUrl.Should().Be("https://test.nucilandia.ro:8080/api");
            settings.ApiKey.Should().Be("key-with_special.chars!");
            settings.HmacSharedSecretKey.Should().Be("secret+with=special&chars");
        }

        [TestCase("solaire@example.org", "Praise the Sun!", "Hello, World!")]
        [TestCase("用户@例子.测试", "测试主题 🎉", "测试正文 🌟")]
        public async Task GivenAnInjectedTransport_WhenResolvingTheClientAndSending_ThenTheRegistrationPipelineDispatchesTheRequest(
            string recipient,
            string subject,
            string body)
        {
            using StubHttpMessageHandler handler = new();
            handler.RespondWithJson(200, SuccessJson);

            provider.Dispose();
            services.AddSingleton<INuciNotificationsClient>(serviceProvider =>
            {
                NuciNotificationsSettings settings = serviceProvider.GetRequiredService<NuciNotificationsSettings>();
                NuciApiClient apiClient = new(settings.BaseUrl, new HttpClient(handler, disposeHandler: false));

                return new NuciNotificationsClient(settings, apiClient);
            });

            provider = services.BuildServiceProvider();

            INuciNotificationsClient resolvedClient = provider.GetRequiredService<INuciNotificationsClient>();
            resolvedClient.Should().BeOfType<NuciNotificationsClient>();
            await resolvedClient.SendEmail(null, recipient, subject, body);

            handler.CallCount.Should().Be(1);
            handler.Requests[0].Method.Should().Be("POST");
            handler.Requests[0].RequestUri!.AbsoluteUri.Should().Be(BaseUrl + "/Email");
            handler.Requests[0].Headers["Authorization"].Should().ContainSingle().Which.Should().Be("Bearer TestPassword!");

            SendEmailRequest received = JsonSerializer.Deserialize<SendEmailRequest>(handler.Requests[0].Body, WebOptions)!;
            received.Recipient.Should().Be(recipient);
            received.Subject.Should().Be(subject);
            received.Body.Should().Be(body);
        }

        private static ServiceProvider BuildProvider(IConfiguration configuration)
        {
            ServiceCollection services = new();
            services.AddNuciNotificationsSettings(configuration);

            return services.BuildServiceProvider();
        }

        private static IConfiguration BuildConfiguration()
            => new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NuciNotificationsSettings:BaseUrl"] = BaseUrl,
                    ["NuciNotificationsSettings:ApiKey"] = "TestPassword!",
                    ["NuciNotificationsSettings:HmacSharedSecretKey"] = "Test1234!"
                })
                .Build();
    }
}
