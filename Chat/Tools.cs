
//    P.O.L.D.I. 2 - Private Offline Local Digital Intelligence Two
//    Copyright (C) 2026  Marcel Timm, RhinoDevel
//
//    This program is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    This program is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with this program.  If not, see <https://www.gnu.org/licenses/>.

// Marcel Timm, RhinoDevel, 2026dec22

using System.Collections.Generic;
using System.Text.Json;

namespace PoldiTwo.Chat;

internal static class Tools
{
    internal static readonly Tool WebSearch = new Tool
    {
        Name = "web_search",
        Description = "Search the internet using SearXNG. Use this when current information or web research is needed.",
        Parameters =
            """
            {
                "type": "object",
                "properties": {
                    "query": {
                        "type": "string",
                        "description": "The search query."
                    }
                },
                "required": [ "query" ]
            }
            """,
        GetResultAsync = async args =>
        {
            using JsonDocument o = JsonDocument.Parse(args);
            string query = o.RootElement.GetProperty("query").GetString()!;

            Log.Line($"web_search: \"{query}\"..");

            string? result = await SearXng.GetJson(query);

            return result ?? "Search returned no results.";
        }
    };

    // TODO: Make it work with non-HTML files (assumes all files being HTML right now, e.g. TOML..)!
    internal static readonly Tool WebFetch = new Tool
    {
        Name = "web_fetch",
        Description = "Retrieve the (main) content from a given URL as text or alternatively the complete original HTML. Use this when current information from a specific website is needed.",
        Parameters =
            """
            {
                "type": "object",
                "properties": {
                    "url": {
                        "type": "string",
                        "description": "The URL of the website."
                    },
                    "html": {
                        "type": "boolean",
                        "description": "Request the original HTML."
                    }
                },
                "required": [ "url", "html" ]
            }
            """,
        GetResultAsync = async args =>
        {
            using JsonDocument o = JsonDocument.Parse(args);
            string url = o.RootElement.GetProperty("url").GetString()!;
            bool html = o.RootElement.GetProperty("html").GetBoolean();

            Log.Line($"web_fetch: \"{url}\", as {(html ? "HTML" : "(main content) text")}\"..");

            string? result = html
                ? await Http2Article.GetHtmlAsync(url)
                : await Http2Article.GetMainArticleFromHtmlAsync(url);

            return result ?? "Fetch returned no results.";
        }
    };

    // Add more, when necessary.

    internal static readonly List<Tool> All = [
        WebSearch,
        WebFetch
        // Add more, when necessary.
    ];
}