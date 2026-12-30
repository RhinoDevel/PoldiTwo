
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
using System.Threading;
using System.Threading.Tasks;

namespace PoldiTwo.Inference;

internal static class Singleton
{
    private static Api.Base? _api;

    /// <remarks>
    /// Won't add any msgs. to <paramref name="msgs"/>, if canceled by user via
    /// <paramref name="ct"/>. Otherwise adds new msgs. to the end of
    /// <paramref name="msgs"/>.
    /// </remarks>
    internal static async Task<Api.Response?> SendAsync(
        List<Msg> msgs, CancellationToken ct)
    {
        if(_api is null)
        {
            return null;
        }
        
        try
        {
            return await _api.SendAsync(msgs, ct);
        }
        catch(OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // Canceled by the user, let the caller handle it.
        }
        catch(Exception e)
        {
            Log.Line(
                $"Error: Send failed with exception msg. \"{e.Message}\"!");
            return null;
        }
    }

    internal static bool ReInit(Params p)
    {
        if(!p.IsValid())
        {
            return false;
        }

        switch(p.Type)
        {
            case ApiType.OpenAiCompletions:
            {
                _api = new Api.OpenAi.Completions(p.ApiParams);
                break;     
            }

            default:
            {
                throw new NotImplementedException(
                    "Unsupported API type given!");
            }
        }
        return true;
    }
}