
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
    private static List<Inference.Msg> _msgs = new();

    /// <summary>
    /// Sends all messages from <see cref="_msg"/> and
    /// <paramref name="userPrompt"/> to the inference server and returns the
    /// response and all messages, without modifying <see cref="_msgs"/>.
    /// </summary>
    private static async Task<ResponseAndMsgs?> SendOnlyAsync(
        string userPrompt, CancellationToken ct)
    {
        Debug.Assert(
            _msgs.Count == 0
            || (_msgs.Last().Type == Inference.MsgType.Assistant
                && !string.IsNullOrWhiteSpace(_msgs.Last().Content)
                && _msgs.Last().ToolCallId == null
                && _msgs.Last().ToolCalls == null));

        ResponseAndMsgs? responseAndMsgs;
        List<Inference.Msg> msgs;
        Inference.Api.Response? response;

        if(userPrompt.Trim().Length == 0)
        {
            Debug.Assert(false); // Should not get here.
            return null;
        }

        msgs = [
                .._msgs,
                new Inference.Msg
                {
                    Type = Inference.MsgType.User,
                    Content = userPrompt,
                    ToolCallId = null,
                    ToolCalls = null
                }
            ];

        response = await Inference.Singleton.SendAsync(msgs, ct);
        if(response == null)
        {
            return null;
        }

        responseAndMsgs = new ResponseAndMsgs
        {
            Response = response,
            Msgs = null
        };
        if(response.CtxFullFailure)
        {
            return responseAndMsgs;
        }
        responseAndMsgs.Msgs = msgs;
        return responseAndMsgs;
    }

    internal static async Task<Inference.Api.Response?> SendAsync(
        string userPrompt, CancellationToken ct)
    {
        ResponseAndMsgs? responseAndMsgs;

        responseAndMsgs = await SendOnlyAsync(userPrompt, ct);
        if(responseAndMsgs == null)
        {
            return null;
        }

        if(responseAndMsgs.Response.CtxFullFailure)
        {
            Debug.Assert(responseAndMsgs.Msgs == null);

            // TODO: Implement summarizing, etc.!
            throw new Exception("The context seems to be too small for the request or the response!");
        }

        Debug.Assert(
            responseAndMsgs.Msgs != null
                && _msgs.Count < responseAndMsgs.Msgs.Count);
        _msgs.AddRange(responseAndMsgs.Msgs.Skip(_msgs.Count));

        return responseAndMsgs.Response;
    }

    internal static bool ReInit(Params p)
    {
        if(!p.IsValid())
        {
            return false;
        }

        _msgs.Clear();

        if(!Inference.Singleton.ReInit(p.InferenceParams))
        {
            return false;
        }

        return true;
    }
}