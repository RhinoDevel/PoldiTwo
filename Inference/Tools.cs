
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

using System;
using System.Collections.Generic;
using System.Text.Json;

namespace PoldiTwo.Inference;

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
        GetResultAsync = async (args, ct) =>
        {
            JsonDocument o;
            string? query;
            string? result;

            try
            {
                o = JsonDocument.Parse(args);
            }
            catch(Exception e)
            {
                Log.Line($"Failed to parse arguments as JSON with exception msg. \"{e.Message}\"!");
                return "Error: Failed to parse tool call arguments as valid JSON!";
            }
            using(o)
            {
                try
                {
                    query = o.RootElement.GetProperty("query").GetString();
                }
                catch(Exception e)
                {
                    Log.Line($"Failed to parse \"query\" property's value with exception msg. \"{e.Message}\"!");
                    return "Error: Failed to parse \"query\" property's value from given tool call arguments!";
                }
                if(string.IsNullOrWhiteSpace(query))
                {
                    return "Error: \"query\" property's value from given tool call arguments must be a non-empty string!";
                }
            }

            Log.Line($"web_search: \"{query}\"..");

            // Throws an exception, if user canceled.
            result = await SearXng.GetJson(query, ct);
            if(result == null)
            {
                return "Error: Web search failed!";
            }
            return result;
        }
    };

    internal static readonly Tool WebFetch = new Tool
    {
        Name = "web_fetch",
        Description = "Fetch text content from a given URL.",
        Parameters =
            """
            {
                "type": "object",
                "properties": {
                    "url": {
                        "type": "string",
                        "description": "The URL to fetch text content from."
                    }
                },
                "required": [ "url" ]
            }
            """,
        GetResultAsync = async (args, ct) =>
        {
            JsonDocument o;
            string? url;
            string? result;

            try
            {
                o = JsonDocument.Parse(args);
            }
            catch(Exception e)
            {
                Log.Line($"Failed to parse arguments as JSON with exception msg. \"{e.Message}\"!");
                return "Error: Failed to parse tool call arguments as valid JSON!";
            }
            using(o)
            {
                try
                {
                    url = o.RootElement.GetProperty("url").GetString();
                }
                catch(Exception e)
                {
                    Log.Line($"Failed to parse \"url\" property's value with exception msg. \"{e.Message}\"!");
                    return "Error: Failed to parse \"url\" property's value from given tool call arguments!";
                }
                if(string.IsNullOrWhiteSpace(url))
                {
                    return "Error: \"url\" property's value from given tool call arguments must be a non-empty string!";
                }
            }

            Log.Line($"web_fetch: \"{url}\"..");

            // Throws an exception, if user canceled.
            result = await Http2Article.Get(url, true, ct);
            if(result == null)
            {
                return "Error: Web fetch failed!";
            }
            return result;
        }
    };

    // Add more, when necessary.

    internal static readonly List<Tool> All = [
        WebSearch,
        WebFetch
        // Add more, when necessary.
    ];
}