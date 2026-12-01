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
using MimeKit;
using NUnit.Framework;
using Papercut.Message.Helpers;

namespace Papercut.Message.Tests;

[TestFixture]
public class HtmlMessageRendererSanitizerTests
{
    private static string Render(string html)
    {
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse("a@example.com"));
        message.To.Add(MailboxAddress.Parse("b@example.com"));
        message.Body = new TextPart("html") { Text = html };

        return HtmlMessageRenderer.Render(message, (_, _) => null).Html;
    }

    [TestCase("<a href=\"javascript:alert(1)\">x</a>")]
    [TestCase("<a href=\"&#106;avascript:alert(1)\">x</a>")]
    [TestCase("<a href=\"java&#9;script:alert(1)\">x</a>")]
    [TestCase("<a href=\"java&#10;script:alert(1)\">x</a>")]
    [TestCase("<a href=\"java&#13;script:alert(1)\">x</a>")]
    [TestCase("<a href=\"&#1;javascript:alert(1)\">x</a>")]
    [TestCase("<a href=\" &#9; javascript:alert(1)\">x</a>")]
    [TestCase("<a href=\"JaVa&Tab;ScRiPt:alert(1)\">x</a>")]
    [TestCase("<a href=\"vb&#9;script:msgbox(1)\">x</a>")]
    [TestCase("<a href=\"da&#9;ta:text/html,&lt;script&gt;alert(1)&lt;/script&gt;\">x</a>")]
    [TestCase("<svg><a xlink:href=\"javascript:alert(1)\"><text>x</text></a></svg>")]
    public void ScriptUrls_AreRemoved(string html)
    {
        var rendered = Render(html);

        // Either the attribute is dropped, or the tokenizer left the character
        // reference undecoded and the writer escaped it ("&amp;#13;"), which a
        // browser reads as literal text: not a script URL either way.
        // "&#1;javascript:" or "java&#13;script:" as literal text is a relative
        // URL ('&' and '#' cannot appear in a scheme).
        if (rendered.Contains("&amp;#"))
        {
            rendered.Should().MatchRegex("href=\"[^\"]*&amp;#[0-9]+;[^\"]*\"");
            return;
        }

        rendered.Should().NotContainEquivalentOf("script:alert", "the link is dropped");
        rendered.Should().NotContainEquivalentOf("msgbox");
        rendered.Should().NotContainEquivalentOf("text/html,");
    }

    [Test]
    public void OrdinaryLinks_AreKept()
    {
        Render("<a href=\"https://example.com/page\">x</a>").Should().Contain("https://example.com/page");
    }

    [Test]
    public void ReferrerPolicyAttribute_IsRemoved()
    {
        var rendered = Render("<img src=\"http://attacker.example/t.png\" referrerpolicy=\"unsafe-url\">");

        rendered.Should().Contain("http://attacker.example/t.png");
        rendered.Should().NotContainEquivalentOf("referrerpolicy");
        rendered.Should().NotContainEquivalentOf("unsafe-url");
    }

    [Test]
    public void PingAttribute_IsRemoved()
    {
        Render("<a href=\"https://example.com\" ping=\"http://attacker.example/p\">x</a>")
            .Should().NotContain("attacker.example");
    }

    [Test]
    public void MetaElements_AreRemovedWithoutLosingContent()
    {
        var rendered = Render(
            "<html><head><meta name=\"referrer\" content=\"unsafe-url\">"
            + "<meta http-equiv=\"refresh\" content=\"0;url=http://attacker.example/\"></head>"
            + "<body><p>still here</p></body></html>");

        rendered.Should().NotContainEquivalentOf("<meta");
        rendered.Should().NotContain("attacker.example");
        rendered.Should().Contain("still here");
    }

    [Test]
    public void SvgAnimation_IsRemoved()
    {
        var rendered = Render(
            "<svg><a><set attributeName=\"href\" to=\"javascript:alert(1)\"/>"
            + "<animate attributeName=\"href\" values=\"javascript:alert(1)\"/><text>x</text></a></svg>");

        rendered.Should().NotContainEquivalentOf("javascript:");
        rendered.Should().Contain("<text>x</text>");
    }
}
