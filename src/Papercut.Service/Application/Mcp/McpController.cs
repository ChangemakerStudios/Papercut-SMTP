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


namespace Papercut.Service.Application.Mcp;

[Route("api/[controller]")]
public class McpController(McpEndpointState endpointState) : ControllerBase
{
    [HttpGet]
    public McpStatusDto Get()
    {
        // what is being served, not the setting: a change only applies after a restart
        var enabled = endpointState.IsMapped;

        return new McpStatusDto
        {
            Enabled = enabled,
            Url = enabled
                ? $"{this.PublicScheme()}://{this.Request.Host}{this.Request.PathBase}{McpServerSettings.EndpointPath}"
                : null
        };
    }

    /// <summary>
    ///     Behind a TLS-terminating proxy the request reaches us as http; the URL
    ///     shown for copying into an MCP client should be the https one the proxy
    ///     serves. Only used to display the URL, so trusting the header is harmless.
    /// </summary>
    private string PublicScheme()
    {
        var forwarded = this.Request.Headers["X-Forwarded-Proto"].ToString().Split(',')[0].Trim();

        return forwarded.Equals("https", StringComparison.OrdinalIgnoreCase) ? "https" : this.Request.Scheme;
    }

    public class McpStatusDto
    {
        public bool Enabled { get; set; }

        public string? Url { get; set; }
    }
}
