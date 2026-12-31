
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
using System.ClientModel;
using System.ClientModel.Primitives;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenAI.Chat;

namespace PoldiTwo.Inference.Api.OpenAi;

internal class Completions : Base
{
    private ChatClient _client;
    private ChatCompletionOptions _options;

    private static ChatTool CreateChatTool(Tool tool)
    {
        return ChatTool.CreateFunctionTool(
            functionName: tool.Name,
            functionDescription: tool.Description,
            functionParameters: BinaryData.FromBytes(
                Encoding.UTF8.GetBytes(tool.Parameters)));
    }

    private static List<ChatTool> CreateChatTools()
    {
        return Tools.All.Select(CreateChatTool).ToList();
    }

    /// <summary>
    /// Creates a version of the given message history in the format that the
    /// Completion API supports.
    /// </summary>
    private static List<ChatMessage> CreateComplMsgs(List<Msg> msgs)
    {
        List<ChatMessage> retVal = new();

        foreach(var msg in msgs)
        {
            switch(msg.Type)
            {
                case MsgType.System:
                {
                    retVal.Add(new SystemChatMessage(msg.Content));
                    break;
                }
                case MsgType.User:
                {
                    retVal.Add(new UserChatMessage(msg.Content));
                    break;
                }
                case MsgType.Assistant:
                {
                    List<ChatToolCall> calls;
                    AssistantChatMessage complMsg;

                    if(msg.ToolCalls == null)
                    {
                        // This is an assistant msg. w/o tool calls.
                        retVal.Add(new AssistantChatMessage(msg.Content));
                        break;
                    }

                    // This is an assistant msg. with tool calls.
                    Debug.Assert(0 < msg.ToolCalls.Count);

                    calls = new();
                    foreach(var toolCall in msg.ToolCalls)
                    {
                        Debug.Assert(0 < toolCall.Id.Trim().Length);
                        Debug.Assert(0 < toolCall.Name.Trim().Length);
                        //toolCall.Args

                        calls.Add(
                            ChatToolCall.CreateFunctionToolCall(
                                toolCall.Id,
                                toolCall.Name,
                                BinaryData.FromString(toolCall.Args)));
                    }

                    complMsg = new AssistantChatMessage(calls);
                    if(msg.Content != null)
                    {
                        Debug.Assert(0 < msg.Content.Trim().Length);
                        complMsg.Content.Add(
                            ChatMessageContentPart.CreateTextPart(msg.Content));
                    }
                    retVal.Add(complMsg);
                    break;
                }
                case MsgType.Tool:
                {
                    Debug.Assert(!string.IsNullOrWhiteSpace(msg.ToolCallId));
                    
                    // If max. length changes, we do NOT care, here..
                    //Debug.Assert(msg.Content.Length <= _p.MaxToolResultLen);
                    retVal.Add(
                        new ToolChatMessage(msg.ToolCallId, msg.Content));
                    break;
                }

                default:
                {
                    Debug.Assert(false); // Must not get here.
                    throw new NotSupportedException("Unsupported msg. type!");
                }
            }
        }
        return retVal;
    }

    internal Completions(Params p) : base(p)
    {
        _client = new(
            _p.Model,
            new ApiKeyCredential(_p.ApiKeyCredential),
            new OpenAI.OpenAIClientOptions
            {
                Endpoint = new Uri(_p.Url)
            });

        _options = new()
        {
            //Tools // See below.
            //, IncludeLogProbabilities
            //, ReasoningEffortLevel

            // Do NOT use MaxOutputTokenCount here, otherwise
            // ChatFinishReason.Length could mean either context full or max.
            // output token count reached.
        };
        foreach (ChatTool tool in CreateChatTools())
        {
            _options.Tools.Add(tool);
        }
    }

    internal override async Task<Response?> SendAsync(
        List<Msg> msgs, CancellationToken ct)
    {
        string? finalRespStr = null;

        var complMsgs = CreateComplMsgs(msgs);
        int totalTokenCount = 0;
        int lastReasoningTokenCount = 0;
        List<Msg> newMsgs = new();

        while(true) // Response retrieval and tool use loop. // TODO: Add a limit!
        {
            // Variables to hold retrieved data:
            StringBuilder response = new();
            Dictionary<int, (string Id, string Name, List<byte> Args)>
                toolCalls = new(); // To collect streamed tool calls.
            ChatFinishReason? finishReason = null;

            bool exitLoop;
            
            try
            {
                await foreach ( // Get all data for current msg. history.
                    var complUpd
                            // Throws exceptions (e.g., if no connection).
                            in _client.CompleteChatStreamingAsync(
                                complMsgs, _options, ct))
                {
                    if(complUpd.FinishReason is not null)
                    {
                        finishReason = complUpd.FinishReason;
                    }

                    if(complUpd.Usage is not null)
                    {
                        totalTokenCount = complUpd.Usage.TotalTokenCount;

                        if(complUpd.Usage.OutputTokenDetails != null)
                        {
                            lastReasoningTokenCount =
                                complUpd.Usage.OutputTokenDetails.ReasoningTokenCount;
                        }
                    }

                    foreach (var complUpdPart in complUpd.ContentUpdate)
                    {
                        if(_p.OnCompletionUpdate != null)
                        {
                            _p.OnCompletionUpdate(complUpdPart.Text);
                        }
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
            }
            catch (ClientResultException e)
            {
                // Detect, if the reason for the exception is that the data does
                // not fit in the context / K/V cache.
                //
                // It works this way with:
                //
                // - Basalt 0.12.0.
                // - Llama.app 0.16.0 with llama.cpp b12970.

                PipelineResponse? rawResponse;
                string body;
                JsonDocument? json;
                string message;

                if(e.Status != 400)
                {
                    throw;
                }
                rawResponse = e.GetRawResponse();
                if(rawResponse is null)
                {
                    throw;
                }
                body = rawResponse.Content.ToString();

                json = null;
                try
                {
                    json = JsonDocument.Parse(body);
                }
                catch(Exception)
                {
                    // Do nothing.
                }
                if(json is null)
                {
                    throw;
                }

                using(json)
                {
                    if(json.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        throw;
                    }
                    if(!json.RootElement.TryGetProperty("error", out var error))
                    {
                        throw;
                    }
                    if(error.ValueKind != JsonValueKind.Object)
                    {
                        throw;
                    }
                    if(!error.TryGetProperty("message", out var messageEle))
                    {
                        throw;
                    }
                    if(messageEle.ValueKind != JsonValueKind.String)
                    {
                        throw;
                    }
                    message = messageEle.GetString()!;
                }

                if(!message.Contains("exceed", StringComparison.OrdinalIgnoreCase))
                {
                    throw;
                }
                if(!message.Contains("context", StringComparison.OrdinalIgnoreCase))
                {
                    throw;
                }

                // TODO: Do something with it (1/2)!
                Log.Line("The context seems to be too small for the request.");
                throw;
            }

            // Prevent processing a partial resonse, if user canceled.
            ct.ThrowIfCancellationRequested();

            switch(finishReason) // Handle retrieved data.
            {
                case ChatFinishReason.Stop:
                {
                    // Normal assistant response.
                    Debug.Assert(toolCalls.Count == 0);
                    
                    finalRespStr = response.ToString();

                    Debug.Assert(!string.IsNullOrWhiteSpace(finalRespStr));
                    
                    complMsgs.Add(new AssistantChatMessage(finalRespStr));
                    newMsgs.Add(
                        new Msg
                        {
                            Type = MsgType.Assistant,
                            Content = finalRespStr,
                            ToolCallId = null,
                            ToolCalls = null
                        });
                    exitLoop = true;
                    break;
                }
                case ChatFinishReason.ToolCalls:
                {
                    string respStr;
                    List<ChatToolCall> calls = new();
                    List<ToolCall> msgToolCalls = new();
                    AssistantChatMessage callsMsg;
                    Msg newMsg;

                    // Reconstruct assistant tool-call message.
                    foreach (var call in toolCalls.OrderBy(x => x.Key))
                    {
                        byte[] argsArr;
                        ToolCall msgToolCall;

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

                        argsArr = call.Value.Args.ToArray();

                        Log.Line($"Tool call ID: \"{call.Value.Id}\", name: \"{call.Value.Name}\", arguments: \"{Encoding.UTF8.GetString(argsArr)}\"");

                        msgToolCall = new ToolCall
                            {
                                Id = call.Value.Id,
                                Name = call.Value.Name,
                                Args = Encoding.UTF8.GetString(argsArr)
                            };
                        msgToolCalls.Add(msgToolCall);

                        calls.Add(
                            ChatToolCall.CreateFunctionToolCall(
                                msgToolCall.Id,
                                msgToolCall.Name,
                                BinaryData.FromString(msgToolCall.Args)));
                    }
                    newMsg = new Msg
                        {
                            Type = MsgType.Assistant,
                            Content = null, // Maybe filled below.
                            ToolCallId = null,
                            ToolCalls = msgToolCalls
                        };
                    callsMsg = new AssistantChatMessage(calls);
                    respStr = response.ToString();
                    if(0 < respStr.Trim().Length)
                    {
                        Debug.Assert(newMsg.Content == null);
                        newMsg.Content = respStr;

                        callsMsg.Content.Add(
                            ChatMessageContentPart.CreateTextPart(respStr));
                    }
                    newMsgs.Add(newMsg);
                    complMsgs.Add(callsMsg);

                    // Execute requested tool calls.
                    foreach (var toolCall in calls)
                    {
                        var t = Tools.All.FirstOrDefault(
                                    t => t.Name == toolCall.FunctionName);
                        string result;
                        Msg newToolCallMsg;

                        if(t == default)
                        {
                            result = $"Error: There is no tool named \"{toolCall.FunctionName}\"!";
                        }
                        else
                        {
                            // May throw an exception, if user canceled.
                            result = await t.GetResultAsync(
                                toolCall.FunctionArguments.ToString(), ct);   
                        }

                        ct.ThrowIfCancellationRequested();

                        newToolCallMsg = new Msg
                            {
                                Type = MsgType.Tool,
                                Content = GetCutOffToolResult(result),
                                ToolCallId = toolCall.Id,
                                ToolCalls = null
                            };
                        newMsgs.Add(newToolCallMsg);

                        complMsgs.Add(
                            new ToolChatMessage(
                                newToolCallMsg.ToolCallId,
                                newToolCallMsg.Content));
                        
                    }

                    // Let the LLM continue with the tool results.
                    exitLoop = false;
                    break;
                }

                case ChatFinishReason.Length:
                {
                    // TODO: Do something with it (2/2)!
                    Log.Line("The context seems to be too small for the response.");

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

        if(finalRespStr is null)
        {
            return null;
        }

        msgs.AddRange(newMsgs);

        return new Response
        {
            AssistantMsg = finalRespStr,
            TotalTokenCount = totalTokenCount,
            LastReasoningTokenCount = lastReasoningTokenCount
        };
    }
}