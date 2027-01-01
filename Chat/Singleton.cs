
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

// Marcel Timm, RhinoDevel, 2026dec30

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PoldiTwo.Chat;

internal static class Singleton
{
    private const string _user = "User";
    private const string _assistant = "Assistant";

    private static readonly List<Inference.Msg> _msgs = new();

    /// <summary>
    /// Sends all messages from given <paramref name="msgs"/> and
    /// <paramref name="userPrompt"/> to the inference server and returns the
    /// response without modifying <see cref="_msgs"/>, adding new messages to
    /// <paramref name="msgs"/> instead.
    /// </summary>
    private static async Task<Inference.Api.Response?> SendAsync(
        List<Inference.Msg> msgs, string userPrompt, CancellationToken ct)
    {
        Debug.Assert(
            (msgs.Count == 1 && msgs.First().Type == Inference.MsgType.System)
                || (msgs.Last().Type == Inference.MsgType.Assistant
                    && !string.IsNullOrWhiteSpace(msgs.Last().Content)
                    && msgs.Last().ToolCallId == null
                    && msgs.Last().ToolCalls == null));

        if(userPrompt.Trim().Length == 0)
        {
            Debug.Assert(false); // Should not get here.
            return null;
        }

        // Add user prompt message to (given) messages list.
        msgs.Add(
            new Inference.Msg
            {
                Type = Inference.MsgType.User,
                Content = userPrompt,
                ToolCallId = null,
                ToolCalls = null
            });

        // Will probably add additional messages to (given) messages list.
        return await Inference.Singleton.SendAsync(msgs, ct);
    }

    /// <summary>
    /// Returns the dialog created as a string from the given
    /// <paramref name="msgs"/>.
    /// </summary>
    /// <remarks>
    /// Returns an empty string, if something unexpected was detected in
    /// input data.
    /// </remarks>
    internal static string GetDialog(List<Inference.Msg> msgs)
    {
        var dialog = string.Empty;
        Inference.MsgType expType;

        if(msgs.Count == 0)
        {
            Debug.Assert(false); // Should not happen.
            return string.Empty;
        }
        if(msgs.First().Type != Inference.MsgType.System)
        {
            Debug.Assert(false); // Should not happen.
            return string.Empty;
        }
        if(msgs.Count < 3)
        {
            Debug.Assert(false); // Should not happen.
            return string.Empty;
        }

        expType = Inference.MsgType.User;
        for (int i = 1; i < msgs.Count; ++i)
        {
            if (expType != msgs[i].Type)
            {
                Debug.Assert(false); // Should not happen.
                Log.Line($"Warning: Unexpected message type at index {i}. Doing nothing.");
                return string.Empty;
            }

            switch(expType/*msgs[i].Type*/)
            {
                case Inference.MsgType.User:
                {
                    if(string.IsNullOrWhiteSpace(msgs[i].Content))
                    {
                        Log.Line($"Warning: Empty or whitespace-only message at index {i} (user msg.). Doing nothing.");
                        return string.Empty;
                    }

                    if(dialog.Length != 0)
                    {
                        dialog += Environment.NewLine;
                        dialog += Environment.NewLine;
                    }
                    dialog += _user;
                    dialog += ":" + Environment.NewLine;
                    dialog += Environment.NewLine;
                    dialog += msgs[i].Content;

                    expType = Inference.MsgType.Assistant;
                    break;
                }
                case Inference.MsgType.Assistant:
                {
                    if(i + 1 != msgs.Count
                        && msgs[i + 1].Type == Inference.MsgType.Tool)
                    {
                        // Maybe not always the case..?
                        Debug.Assert(msgs[i].Content == null);

                        expType = Inference.MsgType.Tool;
                        break;
                    }

                    dialog += Environment.NewLine;
                    dialog += Environment.NewLine;
                    dialog += _assistant;
                    dialog += ":" + Environment.NewLine;
                    dialog += Environment.NewLine;
                    dialog += msgs[i].Content;

                    expType = Inference.MsgType.User;
                    break;
                }
                case Inference.MsgType.Tool:
                {
                    expType = Inference.MsgType.Assistant;
                    break;
                }

                default:
                {
                    Debug.Assert(false); // Should not get here.
                    throw new Exception("Unsupported expected msg. type!");
                }
            }
        }
        return dialog;
    }

    /// <remarks>
    /// Returns an empty list on error.
    /// </remarks>
    private static List<Inference.Msg> GetCompressed()
    {
        // At least a system prompt, a user prompt and an assistant prompt
        // message need to exist.
        Debug.Assert(3 <= _msgs.Count);
        Debug.Assert(_msgs.First().Type == Inference.MsgType.System);
        Debug.Assert(_msgs[1].Type == Inference.MsgType.User);
        Debug.Assert(_msgs[2].Type == Inference.MsgType.Assistant);

        var dialog = GetDialog(_msgs);

        if(dialog.Length == 0)
        {
            Debug.Assert(false); // Should not happen.
            return [];
        }

        throw new NotImplementedException(); // TODO: Implement!
    }

    internal static async Task<Inference.Api.Response?> SendAsync(
        string userPrompt, CancellationToken ct)
    {
        List<Inference.Msg> msgs = [ .._msgs ];

        // Try inference with the full current message "history" first.
        var response = await SendAsync(msgs, userPrompt, ct);

        if(response == null)
        {
            return null;
        }

        if(response.CtxFullFailure)
        {
            msgs = GetCompressed();
            if(msgs.Count == 0)
            {
                return null;
            }

            response = await SendAsync(msgs, userPrompt, ct);
            if(response == null)
            {
                return null;
            }
            if(response.CtxFullFailure)
            {
                Debug.Assert(false); // Should not get here..
                Log.Line("Error: Context full failure happened again after message compression!");
                return null;
            }

            // Update static messages list.
            _msgs.Clear();
            _msgs.AddRange(msgs);
            
            return response;
        }

        // Add new messages to static messages list.
        Debug.Assert(msgs != null && _msgs.Count < msgs.Count);
        _msgs.AddRange(msgs.Skip(_msgs.Count));

        return response;
    }

    internal static bool ReInit(Params p)
    {
        if(!p.IsValid())
        {
            return false;
        }

        _msgs.Clear();

        _msgs.Add(
            new Inference.Msg
            {
                Type = Inference.MsgType.System,
                Content = C.D<string>("chat:sysPrompt"),
                ToolCallId = null,
                ToolCalls = null
            });
        Debug.Assert(!string.IsNullOrWhiteSpace(_msgs.Last().Content));

        if(!Inference.Singleton.ReInit(p.InferenceParams))
        {
            return false;
        }

        return true;
    }
}