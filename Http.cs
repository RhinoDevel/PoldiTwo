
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

// Marcel Timm, RhinoDevel, 2024nov19

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace PoldiTwo
{
    /// <summary>
    /// A simple HTTP client.
    /// </summary>
    internal static class Http
    {
        private static readonly string _userAgent =
            C.D<string>("http:userAgent");
        private static readonly int _timeout = // Seconds
            C.D<int>("http:timeout");

        private static readonly HttpClient _client;

        static Http()
        {
            _client = new HttpClient(
                new SocketsHttpHandler
                {
                    // To avoid retaining stale DNS entries for too long.
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5) // Hard-coded

                    //, SslOptions =
                    //{
                    //    // Allow self-signed server certificates (warning,
                    //    // this would allow interceptions).
                    //    RemoteCertificateValidationCallback =
                    //        (sender, cert, chain, errors) => true
                    //}
                })
                {
                    Timeout = TimeSpan.FromSeconds(_timeout)
                };

            _client.DefaultRequestHeaders.UserAgent.ParseAdd(_userAgent);
        }

        internal static async Task<(string Content, string? ContentType)?>
            GetContentAsync(string url, CancellationToken ct)
        {
            try
            {
                using HttpResponseMessage response = await _client.GetAsync(
                    url, ct);
                string content;
                string? contentType;

                // .GetStringAsync() does this implicitly, .GetAsync() does not.
                response.EnsureSuccessStatusCode();

                content = await response.Content.ReadAsStringAsync(ct);
                contentType = response.Content.Headers.ContentType?.MediaType;

                return (content, contentType);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // Let the caller handle the cancelation.
            }
            catch (Exception e)
            {
                Log.Line($"Error: Request to URL \"{url}\" failed with exception (msg.: \"{e.Message}\")!");
                return null;
            }
        }

        internal static async Task<string?> GetStrAsync(
            string url, CancellationToken ct)
        {
            var result = await GetContentAsync(url, ct);

            if(result is null)
            {
                return null; // (called method logs on error)
            }
            return result.Value.Content;
        }
    }
}
