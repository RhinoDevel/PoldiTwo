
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

    private static readonly string _chatSysPrompt;

    private static readonly int _summarizeMaxWordCount;

    private static readonly string _summarizeDialogOnlySysPrompt;

    private static readonly string _summarizeChatSysPromptPostfixFormat;

    /// <remarks>
    /// Parameter 0 is the dialog, 1 is the maximum count of words for the
    /// summary, parameter 2 is the current date.
    /// </remarks>
    private static readonly string _summarizeDialogOnlyFormat;

    private static readonly List<Inference.Msg> _msgs = new();

    static Singleton()
    {
        _chatSysPrompt = C.D<string>("chat:sysPrompt");

        _summarizeDialogOnlySysPrompt = C.D<string>(
            "summarize:dialogOnlySysPrompt");
        _summarizeMaxWordCount = C.D<int>("summarize:maxWordCount");
        _summarizeDialogOnlyFormat = C.D<string>("summarize:dialogOnlyFormat");
        _summarizeChatSysPromptPostfixFormat = C.D<string>(
            "summarize:chatSysPromptPostfixFormat");
    }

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
    /// Returns an empty string on error.
    /// </remarks>
    internal static string GetDialog(List<Inference.Msg> msgs)
    {
        var dialog = string.Empty;

        for (int i = 0; i < msgs.Count; ++i)
        {
            var expType = i % 2 == 0
                    ? Inference.MsgType.User
                    : Inference.MsgType.Assistant;

            if (expType != msgs[i].Type)
            {
                Log.Line($"Error: Unexpected message type at index {i}!");
                return string.Empty;
            }
            if (string.IsNullOrWhiteSpace(msgs[i].Content))
            {
                Log.Line($"Error: Empty or whitespace-only message at index {i}!");
                return string.Empty;
            }

            if (i != 0)
            {
                dialog += Environment.NewLine;
                dialog += Environment.NewLine;
            }

            dialog += msgs[i].Type == Inference.MsgType.User
                ? _user
                : _assistant;

            dialog += ":" + Environment.NewLine;
            dialog += Environment.NewLine;
            dialog += msgs[i].Content;
        }
        return dialog;
    }

    /// <remarks>
    /// Returns an empty list on error.
    /// </remarks>
    private static async Task<List<Inference.Msg>> GetCompressed(
        CancellationToken ct)
    {
        // At least a system prompt, a user prompt and an assistant prompt
        // message need to exist.
        Debug.Assert(3 <= _msgs.Count);
        Debug.Assert(_msgs.First().Type == Inference.MsgType.System);
        Debug.Assert(_msgs[1].Type == Inference.MsgType.User);
        Debug.Assert(_msgs[2].Type == Inference.MsgType.Assistant);

        List<Inference.Msg> dialogMsgs;
        string dialog;
        List<Inference.Msg> msgs;
        Inference.Api.Response? response;
        string summary;
        int keepFirstIndex;
        List<Inference.Msg> keepMsgs;

        // Skip system, "tool call" assistant and tool messages.
        var userAndAssistantMsgs = _msgs
                .Where(
                    msg =>
                        msg.Type == Inference.MsgType.User
                        || (msg.Type == Inference.MsgType.Assistant
                                && msg.Content is not null))
                .ToList();

        Debug.Assert(
            userAndAssistantMsgs.TrueForAll(
                msg => !string.IsNullOrWhiteSpace(msg.Content)
                    && msg.ToolCallId is null
                    && msg.ToolCalls is null)); // <- Not 100% sure about this..

        int halfUserAndAssistantMsgsCount =
            userAndAssistantMsgs.Count / 2; // Truncates

        if(halfUserAndAssistantMsgsCount == 0)
        {
            Debug.Assert(false); // Should not happen.
            return [];
        }

        dialogMsgs = userAndAssistantMsgs
            .Take(halfUserAndAssistantMsgsCount)
            .ToList();

        dialog = GetDialog(dialogMsgs);
        if(dialog.Length == 0)
        {
            Debug.Assert(false); // Should not happen.
            return [];
        }

        // TODO: Add support for already existing summary!

        msgs = [
            new Inference.Msg
            {
                Type = Inference.MsgType.System,
                Content = _summarizeDialogOnlySysPrompt,
                ToolCallId = null,
                ToolCalls = null
            }
        ];

        // TODO: Stop sending output via callback!
        response = await SendAsync(
            msgs,
            string.Format(
                _summarizeDialogOnlyFormat,
                dialog,
                _summarizeMaxWordCount,

                // TODO: Use correct date!
                //dialogMsgs[0].UtcCreatedAt.ToLocalTime().Date
                Temporal.GetDate(DateTime.Now.Date)),
            ct);
        if(response == null || response.CtxFullFailure)
        {
            return [];
        }

        summary = response.AssistantMsg;
        if(summary.Trim().Length == 0)
        {
            Debug.Assert(false); // Should not happen.
            return [];
        }
        Log.Line($"Summary length: {Str.GetWordCount(summary)} words. Req. were at most {_summarizeMaxWordCount} words.");

        keepFirstIndex = _msgs.IndexOf(dialogMsgs.Last()) + 1;
        if(keepFirstIndex == 0)
        {
            Debug.Assert(false); // Must not happen.
            return [];
        }
        Debug.Assert(
            _msgs[keepFirstIndex - 1].Type == Inference.MsgType.Assistant);
        keepMsgs = _msgs.Skip(keepFirstIndex).ToList();
        Debug.Assert(keepMsgs.First().Type == Inference.MsgType.User);
        
        return [
            new Inference.Msg
            {
                Type = Inference.MsgType.System,
                Content = _chatSysPrompt
                    + Environment.NewLine
                    + string.Format(
                        _summarizeChatSysPromptPostfixFormat, summary),
                ToolCallId = null,
                ToolCalls = null
            },
            ..keepMsgs
        ];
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

        if(response.CtxFullFailure

        // TODO: Debugging!
        //
#if DEBUG
            || 16 < msgs.Count 
#endif //DEBUG
            )
        {
            msgs = await GetCompressed(ct);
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
                Content = _chatSysPrompt,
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