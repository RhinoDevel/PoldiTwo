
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

namespace PoldiTwo.Inference.Api;

internal class Params
{
    internal string CutOffMarker { get; set; } = string.Empty;
    internal int MaxToolResultLen { get; set; }
    internal string Model { get; set; } = string.Empty;
    internal string ApiKeyCredential { get; set; } = string.Empty;
    internal string Url { get; set; } = string.Empty;
    internal Action<string>? OnCompletionUpdate = null;

    internal Params()
    {
        // Result will be invalid.
    }

    internal Params(Params p)
    {
        CutOffMarker = p.CutOffMarker;
        MaxToolResultLen = p.MaxToolResultLen;
        Model = p.Model;
        ApiKeyCredential = p.ApiKeyCredential;
        Url = p.Url;
        OnCompletionUpdate = p.OnCompletionUpdate;
    }

    internal bool IsValid()
    {
        if(CutOffMarker.Trim().Length == 0)
        {
            return false;
        }
        if(MaxToolResultLen <= CutOffMarker.Length)
        {
            return false;
        }
        if(Model.Trim().Length == 0)
        {
            return false;
        }
        //ApiKeyCredentials
        if(Url.Trim().Length == 0)
        {
            return false;
        }
        //OnCompletionUpdate
        
        return true;
    }
}