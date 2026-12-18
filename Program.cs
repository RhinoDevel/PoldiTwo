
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

// Marcel Timm, RhinoDevel, 2026dec17

using System;
using System.ClientModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using OpenAI.Chat;

namespace PoldiTwo;

internal static class Program
{
    private static readonly ChatTool _webSearchTool =
        ChatTool.CreateFunctionTool(
            functionName: "web_search",
            functionDescription:
                "Search the internet using SearXNG. Use this when current information or web research is needed.",
            functionParameters: BinaryData.FromBytes(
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
                """u8.ToArray()));

    private static readonly ChatTool _webFetchTool =
        ChatTool.CreateFunctionTool(
            functionName: "web_fetch",
            functionDescription:
                "Retrieve the (main) content from a given URL as text only. Use this when current information from a specific website is needed.",
            functionParameters: BinaryData.FromBytes(
                """
                {
                    "type": "object",
                    "properties": {
                        "url": {
                            "type": "string",
                            "description": "The URL of the website."
                        }
                    },
                    "required": [ "url" ]
                }
                """u8.ToArray()));

    internal static void ConsoleWrite(
        string text, ConsoleColor foregroundColor, ConsoleColor backgroundColor)
    {
        var fg = Console.ForegroundColor;
        var bg = Console.BackgroundColor;

        Console.ForegroundColor = foregroundColor;
        Console.BackgroundColor = backgroundColor;
        Console.Write(text);
        Console.ForegroundColor = fg;
        Console.BackgroundColor = bg;
    }

    internal static void ConsoleWriteLine(
        string text, ConsoleColor foregroundColor, ConsoleColor backgroundColor)
    {
        ConsoleWrite(text, foregroundColor, backgroundColor);
        Console.WriteLine();
    }

    internal static async Task<int> Main()
    {
        string cutOffMarker = "<TOOL RESPONSE WAS CUT OFF HERE (TOO LONG)>";
        int maxToolResultLen = C.D<int>("global:maxToolResultLen");
        Debug.Assert(cutOffMarker.Length < maxToolResultLen);

        ChatClient client = new(
            C.D<string>("openai:model"),
            new ApiKeyCredential(C.D<string>("openai:apiKeyCredential")),
            new OpenAI.OpenAIClientOptions
            {
                Endpoint = new Uri(C.D<string>("openai:url"))
            });

        ChatCompletionOptions options = new()
        {
            Tools = { 
                _webSearchTool,
                _webFetchTool
            }
        };

        List<ChatMessage> msgs = new();

        long totalTokenCount = 0;

        Console.OutputEncoding = Encoding.UTF8;

        while(true) // Conversation loop.
        {
            string? userPrompt;

            ConsoleWriteLine(
                $"[USER] (token count: {totalTokenCount})",
                ConsoleColor.White,
                ConsoleColor.Green);
            userPrompt = Console.ReadLine();

            if(userPrompt == null)
            {
                return 0;
            }
            if(userPrompt.Trim().Length == 0)
            {
                continue;
            }

            msgs.Add(new UserChatMessage(userPrompt.Trim()));

            ConsoleWriteLine(
                "[ASSISTANT]", ConsoleColor.White, ConsoleColor.Blue);

            while(true) // Response retrieval and tool use loop.
            {
                StringBuilder response = new();
                Dictionary<int, (string Id, string Name, StringBuilder Args)>
                    toolCalls = new(); // To collect streamed tool calls.
                var complUpdates = client.CompleteChatStreaming(msgs, options);

                foreach (var complUpd in complUpdates)
                {
                    if(complUpd.Usage is not null)
                    {
                        totalTokenCount = complUpd.Usage.TotalTokenCount;
                    }

                    foreach (var complUpdPart in complUpd.ContentUpdate)
                    {
                        Console.Write(complUpdPart.Text);
                        response.Append(complUpdPart.Text);
                    }

                    // TODO: Add reasoning to history?!

                    foreach (var toolUpd in complUpd.ToolCallUpdates)
                    {
                        if (!toolCalls.TryGetValue(toolUpd.Index, out var call))
                        {
                            call = (
                                string.Empty,
                                string.Empty,
                                new StringBuilder());
                            toolCalls[toolUpd.Index] = call;
                        }

                        if (toolUpd.ToolCallId != null)
                        {
                            //Log.Line($"Received tool call ID: {toolUpd.ToolCallId}");
                            call.Id = toolUpd.ToolCallId;
                        }

                        if (toolUpd.FunctionName != null)
                        {
                            //Log.Line($"Received function name: {toolUpd.FunctionName}");
                            call.Name = toolUpd.FunctionName;
                        }

                        if (toolUpd.FunctionArgumentsUpdate != null)
                        {
                            // TODO: Seems to be a bug, because each chunk is getting decoded separately!
                            var args = Encoding.UTF8.GetString(
                                    toolUpd.FunctionArgumentsUpdate.ToArray());

                            //Log.Line($"Received arguments: \"{args}\"");
                            call.Args.Append(args);
                        }

                        toolCalls[toolUpd.Index] = call;
                    }
                }

                if (toolCalls.Count == 0)
                {
                    // Normal assistant response.
                    msgs.Add(new AssistantChatMessage(response.ToString()));
                    break;
                }

                if(!string.IsNullOrWhiteSpace(response.ToString()))
                {
                    // TODO: Response should be in the same msg. as the calls (see below)?!
                    msgs.Add(new AssistantChatMessage(response.ToString()));
                }

                // Reconstruct assistant tool-call message.

                List<ChatToolCall> calls = new();

                foreach (var call in toolCalls.OrderBy(x => x.Key))
                {
                    Log.Line($"Tool call ID: \"{call.Value.Id}\", name: \"{call.Value.Name}\", arguments: \"{call.Value.Args}\"");

                    calls.Add(
                        ChatToolCall.CreateFunctionToolCall(
                            call.Value.Id,
                            call.Value.Name,
                            BinaryData.FromString(
                                call.Value.Args.ToString())));
                }

                msgs.Add(new AssistantChatMessage(calls));

                // Execute requested tools.
                foreach (var toolCall in calls)
                {
                    switch (toolCall.FunctionName)
                    {
                        case "web_search":
                        {
                            using JsonDocument args = JsonDocument.Parse(
                                toolCall.FunctionArguments);
                            string query = args.RootElement
                                .GetProperty("query")
                                .GetString()!;

                            //Log.Line($"web_search: \"{query}\"..");

                            string? result = await SearXng.GetJson(query);

                            if(result != null
                                && maxToolResultLen < result.Length)
                            {
                                result = result.Substring(
                                    0, maxToolResultLen - cutOffMarker.Length);
                                result += cutOffMarker;
                                Debug.Assert(result.Length == maxToolResultLen);
                            }

                            msgs.Add(
                                new ToolChatMessage(
                                    toolCall.Id,
                                    result
                                        ?? "Search returned no results."));
                            break;
                        }

                        case "web_fetch":
                        {
                            using JsonDocument args = JsonDocument.Parse(
                                toolCall.FunctionArguments);
                            string url = args.RootElement
                                .GetProperty("url")
                                .GetString()!;

                            //Log.Line($"web_fetch: \"{url}\"..");

                            string? result = Http2Article.Get(url);

                            if(result != null
                                && maxToolResultLen < result.Length)
                            {
                                result = result.Substring(
                                    0, maxToolResultLen - cutOffMarker.Length);
                                result += cutOffMarker;
                                Debug.Assert(result.Length == maxToolResultLen);
                            }

                            msgs.Add(
                                new ToolChatMessage(
                                    toolCall.Id,
                                    result
                                        ?? "Fetch returned no results."));
                            break;
                        }

                        default:
                        {
                            throw new NotImplementedException(
                                $"Unknown tool: {toolCall.FunctionName}");
                        }
                    }
                }

                // Let the LLM continue with the tool results.
            }

            Console.WriteLine();
        }
    }
}
