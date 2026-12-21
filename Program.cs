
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
                "Retrieve the (main) content from a given URL as text or alternatively the complete original HTML. Use this when current information from a specific website is needed.",
            functionParameters: BinaryData.FromBytes(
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

    internal static int Main()
    {
        string cutOffMarker = C.D<string>("global:toolCutOffMarker");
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
            //, IncludeLogProbabilities
            //, ReasoningEffortLevel
        };

        List<ChatMessage> msgs = new();

        int totalTokenCount = 0;
        int lastReasoningTokenCount = 0;

        Console.OutputEncoding = Encoding.UTF8;

        while(true) // Conversation loop.
        {
            string? userPrompt;

            ConsoleWriteLine(
                $"[USER] (last reasoning token count: {lastReasoningTokenCount}; token count: {totalTokenCount})",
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
                // Variables to hold retrieved data:
                StringBuilder response = new();
                Dictionary<int, (string Id, string Name, List<byte> Args)>
                    toolCalls = new(); // To collect streamed tool calls.
                ChatFinishReason? finishReason = null;

                bool exitLoop;
                
                foreach ( // Get all data for current msg. history.
                    var complUpd in client.CompleteChatStreaming(msgs, options))
                {
                    if(complUpd.FinishReason is not null)
                    {
                        finishReason = complUpd.FinishReason;
                    }

                    if(complUpd.Usage is not null) // Necessary?
                    {
                        totalTokenCount = complUpd.Usage.TotalTokenCount;

                        lastReasoningTokenCount =
                            complUpd.Usage.OutputTokenDetails?.ReasoningTokenCount
                                ?? 0;
                    }

                    foreach (var complUpdPart in complUpd.ContentUpdate)
                    {
                        Console.Write(complUpdPart.Text);
                        response.Append(complUpdPart.Text);
                    }

                    foreach (var toolUpd in complUpd.ToolCallUpdates)
                    {
                        if (!toolCalls.TryGetValue(toolUpd.Index, out var call))
                        {
                            call = (string.Empty, string.Empty, new());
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
                             //Log.Line($"Received function arguments.");
                            call.Args.AddRange(
                                toolUpd.FunctionArgumentsUpdate.ToArray());
                        }

                        toolCalls[toolUpd.Index] = call;
                    }

                    // Not adding reasoning/thinking to chat history.
                }

                switch(finishReason) // Handle retrieved data.
                {
                    case ChatFinishReason.Stop:
                    {
                        // Normal assistant response.
                        Debug.Assert(toolCalls.Count == 0);
                        
                        var respStr = response.ToString();

                        Debug.Assert(!string.IsNullOrWhiteSpace(respStr));
                        
                        msgs.Add(new AssistantChatMessage(respStr));
                        exitLoop = true;
                        break;
                    }
                    case ChatFinishReason.ToolCalls:
                    {
                        string respStr;
                        List<ChatToolCall> calls = new();
                        AssistantChatMessage callsMsg;

                        // Reconstruct assistant tool-call message.
                        foreach (var call in toolCalls.OrderBy(x => x.Key))
                        {
                            // No real error handling to throw an exception..
                            if(call.Value.Id.Trim().Length == 0)
                            {
                                throw new Exception(
                                    "Tool call without ID received!");
                            }
                            if(call.Value.Name.Trim().Length == 0)
                            {
                                throw new Exception(
                                    $"Tool call (ID \"{call.Value.Id}\") without name received!");
                            }
                            //call.Value.Args

                            Log.Line($"Tool call ID: \"{call.Value.Id}\", name: \"{call.Value.Name}\", arguments: \"{Encoding.UTF8.GetString(call.Value.Args.ToArray())}\"");

                            calls.Add(
                                ChatToolCall.CreateFunctionToolCall(
                                    call.Value.Id,
                                    call.Value.Name,
                                    BinaryData.FromBytes(
                                        call.Value.Args.ToArray())));
                        }
                        callsMsg = new AssistantChatMessage(calls);
                        respStr = response.ToString();
                        if(!string.IsNullOrWhiteSpace(respStr))
                        {
                            callsMsg.Content.Add(
                                ChatMessageContentPart.CreateTextPart(respStr));
                        }
                        msgs.Add(callsMsg);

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

                                    string? result = SearXng.GetJson(query).Result;

                                    if(result != null
                                        && maxToolResultLen < result.Length)
                                    {
                                        Log.Line("Cutting of web search result..");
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
                                    bool html = args.RootElement
                                        .GetProperty("html")
                                        .GetBoolean();

                                    Log.Line($"web_fetch: \"{url}\", as {(html ? "HTML" : "(main content) text")}\"..");

                                    string? result = html
                                        ? Http2Article.GetHtml(url)
                                        : Http2Article.Get(url);

                                    if(result != null
                                        && maxToolResultLen < result.Length)
                                    {
                                        Log.Line("Cutting of web fetch result..");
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
                        exitLoop = false;
                        break;
                    }

                    case ChatFinishReason.Length:
                    {
                        throw new NotImplementedException(
                            "Incomplete model output due to max. tokens parameter or token limit exceeded!");
                    }
                    case ChatFinishReason.ContentFilter:
                    {
                        throw new NotImplementedException(
                            "Omitted content due to a content filter flag!");
                    }
                    case ChatFinishReason.FunctionCall:
                    {
                        throw new NotImplementedException(
                            "\"Function calls\" are deprecated in favor of tool calls!");
                    }

                    default:
                    {
                        throw new NotImplementedException(
                            $"Unsupported finish reason \"{finishReason}\" given!");
                    }
                }
                if(exitLoop)
                {
                    break;
                }
            }

            Console.WriteLine();
        }
    }
}
