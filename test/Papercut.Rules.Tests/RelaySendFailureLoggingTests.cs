// Papercut
//
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2025 Jaben Cargman
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using AwesomeAssertions;
using Moq;
using NUnit.Framework;
using Papercut.Core.Domain.Message;
using Papercut.Core.Infrastructure.Logging;
using Papercut.Message;
using Papercut.Rules.App.Forwarding;
using Papercut.Rules.Domain.Forwarding;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Papercut.Rules.Tests;

[TestFixture]
public class RelaySendFailureLoggingTests
{
    private const string Password = "PW-do-not-log-4f2a";

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    private sealed class TestForwardRuleDispatch(ILogger logger)
        : ForwardRuleDispatch(new Lazy<IMimeMessageLoader>(() => Mock.Of<IMimeMessageLoader>()), logger)
    {
        public void Fail(ForwardRule rule, MessageEntry entry, Exception ex) => HandleSendFailure(rule, entry, ex);
    }

    private static ForwardRule Rule() => new()
    {
        SmtpServer = "smtp.example.com",
        SmtpPort = 587,
        SmtpUsername = "ops",
        SmtpPassword = Password,
        FromEmail = "ops@example.com",
        ToEmail = "dev@example.com"
    };

    private static string Everything(LogEvent e) =>
        e.RenderMessage() + string.Join("|", e.Properties.Select(p => $"{p.Key}={p.Value}"));

    [Test]
    public void HandleSendFailure_DoesNotLogThePassword()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var rule = Rule();

        new TestForwardRuleDispatch(logger).Fail(rule, new MessageEntry("test.eml"), new InvalidOperationException("550 rejected"));

        sink.Events.Should().ContainSingle();
        var logged = Everything(sink.Events[0]);
        logged.Should().NotContain(Password);
        logged.Should().Contain(rule.Id.ToString()).And.Contain("smtp.example.com");
    }

    [Test]
    public void DestructuringPolicy_MasksPasswordProperties()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration()
            .Destructure.With<SecretMaskingDestructuringPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("Rule {@Rule}", Rule());

        var logged = Everything(sink.Events.Single());
        logged.Should().NotContain(Password);
        logged.Should().Contain(SecretMaskingDestructuringPolicy.Mask).And.Contain("smtp.example.com");
    }

    [Test]
    public void DestructuringPolicy_LeavesOtherTypesAlone()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration()
            .Destructure.With<SecretMaskingDestructuringPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("Value {@Value}", new { Name = "plain", Count = 2 });

        Everything(sink.Events.Single()).Should().Contain("plain").And.NotContain(SecretMaskingDestructuringPolicy.Mask);
    }
}
