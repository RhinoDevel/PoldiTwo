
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

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace PoldiTwo.Inference.Api;

internal abstract class Base
{
    protected Params _p;

    /// <remarks>
    /// Only cuts of tool result, if longer than maximum tool result length.
    /// </remarks>
    protected string GetCutOffToolResult(string result)
    {
        string buf;

        if(result.Length <= _p.MaxToolResultLen)
        {
            return result;
        }

        Log.Line("Cutting of tool result..");
        buf = result.Substring(0, _p.MaxToolResultLen - _p.CutOffMarker.Length);
        buf += _p.CutOffMarker;
        Debug.Assert(buf.Length == _p.MaxToolResultLen);
        return buf;
    }

    internal Base(Params p)
    {
        Debug.Assert(p.IsValid()); // Must have been verified before.
        _p = new(p);
    }

    internal abstract Task<Response?> SendAsync(
        List<Msg> msgs, CancellationToken ct);
}