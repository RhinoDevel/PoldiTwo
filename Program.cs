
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
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using OpenAI.Chat;

namespace PoldiTwo;

internal static class Program
{
    private static readonly ChatTool webSearchTool =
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
                            "description": "The search query"
                        }
                    },
                    "required": [ "query" ]
                }
                """u8.ToArray()));

    private static readonly ChatTool webFetchTool =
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
                            "description": "The URL of the website"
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
                webSearchTool,
                webFetchTool
            }
        };

        List<ChatMessage> msgs = new();

        Console.OutputEncoding = Encoding.UTF8;

        while (true)
        {
            string? userPrompt;
            StringBuilder response;
            bool requiresAction;

            ConsoleWriteLine("[USER]", ConsoleColor.White, ConsoleColor.Green);
            userPrompt = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(userPrompt))
                continue;

            msgs.Add(new UserChatMessage(userPrompt.Trim()));

            do
            {
                requiresAction = false;
                response = new();

                // Collect streamed tool calls.
                Dictionary<int, (string Id, string Name, StringBuilder Args)>
                    toolCalls = new();

                CollectionResult<StreamingChatCompletionUpdate> complUpdates =
                    client.CompleteChatStreaming(msgs, options);

                ConsoleWriteLine(
                    "[ASSISTANT]", ConsoleColor.White, ConsoleColor.Blue);

                foreach (var complUpd in complUpdates)
                {
                    foreach (var complUpdPart in complUpd.ContentUpdate)
                    {
                        Console.Write(complUpdPart.Text);
                        response.Append(complUpdPart.Text);
                    }

                    foreach (var toolUpd in complUpd.ToolCallUpdates)
                    {
                        if (!toolCalls.TryGetValue(toolUpd.Index, out var call))
                        {
                            call = ("", "", new StringBuilder());
                            toolCalls[toolUpd.Index] = call;
                        }

                        if (toolUpd.ToolCallId != null)
                        {
                            Log.Line($"Received tool call ID: {toolUpd.ToolCallId}");
                            call.Id = toolUpd.ToolCallId;
                        }

                        if (toolUpd.FunctionName != null)
                        {
                            Log.Line($"Received function name: {toolUpd.FunctionName}");
                            call.Name = toolUpd.FunctionName;
                        }

                        if (toolUpd.FunctionArgumentsUpdate != null)
                        {
                            call.Args.Append(
                                Encoding.UTF8.GetString(
                                    toolUpd.FunctionArgumentsUpdate.ToArray()));
                        }

                        toolCalls[toolUpd.Index] = call;
                    }
                }

                Console.WriteLine();

                if (toolCalls.Count == 0)
                {
                    // Normal assistant response.

                    msgs.Add(new AssistantChatMessage(response.ToString()));
                }
                else
                {
                    // Reconstruct assistant tool-call message.

                    List<ChatToolCall> calls = new();

                    foreach (var call in toolCalls.OrderBy(x => x.Key))
                    {
                        
                        Log.Line($"Tool call ID: \"{call.Value.Id}\"");
                        Log.Line($"Tool call name: \"{call.Value.Name}\"");
                        Log.Line($"Tool call arguments: \"{call.Value.Args}\"");

                        calls.Add(ChatToolCall.CreateFunctionToolCall(
                            call.Value.Id,
                            call.Value.Name,
                            BinaryData.FromString(call.Value.Args.ToString())));
                    }

                    msgs.Add(new AssistantChatMessage(calls));

                    // Execute requested tools.
                    foreach (var toolCall in calls)
                    {
                        switch (toolCall.FunctionName)
                        {
                            case "web_search":
                            {
                                using JsonDocument args =
                                    JsonDocument.Parse(toolCall.FunctionArguments);

                                string query = args.RootElement
                                    .GetProperty("query")
                                    .GetString()!;

                                Log.Line($"web_search: \"{query}\"..");

                                string? result = await SearXng.GetJson(query);

                                msgs.Add(new ToolChatMessage(
                                    toolCall.Id,
                                    result ?? "Search returned no results."));

                                break;
                            }

                            case "web_fetch":
                            {
                                using JsonDocument args =
                                    JsonDocument.Parse(toolCall.FunctionArguments);

                                string url = args.RootElement
                                    .GetProperty("url")
                                    .GetString()!;

                                Log.Line($"web_fetch: \"{url}\"..");

                                string? result = Http2Article.Get(url);

                                msgs.Add(new ToolChatMessage(
                                    toolCall.Id,
                                    result ?? "Fetch returned no results."));

                                break;
                            }

                            default:
                            {
                                throw new NotImplementedException(
                                    $"Unknown tool: {toolCall.FunctionName}");
                            }
                        }
                    }

                    // Ask the LLM to continue with the tool results.
                    requiresAction = true;
                }
            } while (requiresAction);
        }
    }
}
