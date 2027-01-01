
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

// Marcel Timm, RhinoDevel, 2027jan01

using System.Collections.Generic;

namespace PoldiTwo.Chat;

internal class ResponseAndMsgs
{
    internal required Inference.Api.Response Response { get; set; }

    /// <remarks>
    /// Must be null, if <see cref="Response"/>'s
    /// <see cref="Inference.Api.Response.CtxFullFailure"/> is set to true.
    /// </remarks>
    internal List<Inference.Msg>? Msgs { get; set; } = null;
}