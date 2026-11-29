// The lecturer screen's only network code: posts one lecture PDF to the lecturer's own server (the project's Next.js
// /api/outline and /api/questions routes). The server holds every model key; this sends the PDF, the form fields and
// the lecturer access code, and nothing else. Student play never calls it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace KnowledgeEmpire.Game
{
    public static class LecturerClient
    {
        public const int MaxPdfBytes = 4 * 1024 * 1024;
        private const int OutlineTimeoutSeconds = 150;
        private const int QuestionsTimeoutSeconds = 300;

        /// POST {server}/api/outline. `ok` gets the response body (JSON text) on HTTP 200; otherwise `fail` gets one readable sentence.
        public static IEnumerator Outline(string server, string code, string pdfPath, string title, string sourceTitle, string attribution, Action<string> ok, Action<string> fail)
        {
            var problem = Prepare(ref server, pdfPath, out var form);
            if (problem != null) { fail(problem); yield break; }
            form.AddField("title", title);
            form.AddField("sourceTitle", sourceTitle);
            form.AddField("attribution", attribution);
            using var request = UnityWebRequest.Post(server + "/api/outline", form);
            request.SetRequestHeader("x-lecturer-code", code);
            request.timeout = OutlineTimeoutSeconds;
            yield return request.SendWebRequest();
            var error = Failure(request, server, request.downloadHandler.text);
            if (error != null) fail(error);
            else ok(request.downloadHandler.text);
        }

        /// POST {server}/api/questions. `line` is called for each complete NDJSON line as it arrives, in order. `done` is called exactly once: null on a clean end, else one readable sentence.
        public static IEnumerator Questions(string server, string code, string pdfPath, string conceptId, string conceptTitle, string conceptSummary, IReadOnlyList<string> conceptTitles, int startIndex, Action<string> line, Action<string?> done)
        {
            var problem = Prepare(ref server, pdfPath, out var form);
            if (problem != null) { done(problem); yield break; }
            form.AddField("conceptId", conceptId);
            form.AddField("conceptTitle", conceptTitle);
            form.AddField("conceptSummary", conceptSummary);
            foreach (var t in conceptTitles) form.AddField("conceptTitles", t);
            form.AddField("startIndex", startIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var request = UnityWebRequest.Post(server + "/api/questions", form);
            var lines = new LineHandler(request, line);
            request.downloadHandler.Dispose();
            request.downloadHandler = lines;
            request.SetRequestHeader("x-lecturer-code", code);
            request.timeout = QuestionsTimeoutSeconds;
            yield return request.SendWebRequest();
            var error = Failure(request, server, lines.Text);
            if (error == null) lines.Flush();
            done(error);
        }

        // Checks the address and the file before anything is sent; on success `form` holds the PDF as the `file` part.
        private static string? Prepare(ref string server, string pdfPath, out WWWForm form)
        {
            form = new WWWForm();
            server = (server ?? "").Trim().TrimEnd('/');
            if (!Uri.TryCreate(server, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return "The server address must start with http:// or https://, for example http://localhost:3000.";
            if (string.IsNullOrWhiteSpace(pdfPath) || !File.Exists(pdfPath)) return "That PDF file could not be found.";
            byte[] pdf;
            try
            {
                if (new FileInfo(pdfPath).Length > MaxPdfBytes) return "That PDF is larger than 4 MB; choose a smaller lecture file.";
                pdf = File.ReadAllBytes(pdfPath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "That PDF file could not be read.";
            }
            if (pdf.Length > MaxPdfBytes) return "That PDF is larger than 4 MB; choose a smaller lecture file.";
            if (!StartsWithPdfMagic(pdf)) return "That file is not a PDF.";
            form.AddBinaryData("file", pdf, Path.GetFileName(pdfPath), "application/pdf");
            return null;
        }

        private static bool StartsWithPdfMagic(byte[] bytes)
        {
            var magic = Encoding.ASCII.GetBytes("%PDF-");
            if (bytes.Length < magic.Length) return false;
            for (var i = 0; i < magic.Length; i++) if (bytes[i] != magic[i]) return false;
            return true;
        }

        // One readable sentence for a failed request, or null on success. Never includes the access code.
        private static string? Failure(UnityWebRequest request, string server, string body)
        {
            if (request.result == UnityWebRequest.Result.Success) return null;
            if (request.result == UnityWebRequest.Result.ProtocolError)
            {
                var said = ErrorText(body);
                return said != null
                    ? $"The server answered {request.responseCode}: {said}"
                    : $"The server answered with HTTP status {request.responseCode}.";
            }
            if (request.result == UnityWebRequest.Result.ConnectionError)
                return (request.error ?? "").IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                    ? $"The server at {server} did not finish in time."
                    : $"The server could not be reached at {server}.";
            return "The server's answer could not be read.";
        }

        [Serializable]
        private sealed class ErrorBody { public string? error; }

        private static string? ErrorText(string body)
        {
            try
            {
                var parsed = JsonUtility.FromJson<ErrorBody>(body);
                return string.IsNullOrWhiteSpace(parsed?.error) ? null : parsed!.error;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // Splits the streamed body on '\n' and decodes whole lines only, so a UTF-8 character split across chunks stays intact.
        // While the status is not 2xx it only buffers, so an error body is never passed to `line`.
        private sealed class LineHandler : DownloadHandlerScript
        {
            private readonly UnityWebRequest request;
            private readonly Action<string> line;
            private readonly List<byte> pending = new List<byte>();

            public LineHandler(UnityWebRequest request, Action<string> line) : base(new byte[16 * 1024])
            {
                this.request = request;
                this.line = line;
            }

            public string Text => Encoding.UTF8.GetString(pending.ToArray());

            private bool Streaming => request.responseCode >= 200 && request.responseCode < 300;

            // Unity calls ReceiveData on the main thread for DownloadHandlerScript, so `line` runs on the main thread.
            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                for (var i = 0; i < dataLength; i++) pending.Add(data[i]);
                if (Streaming) EmitWholeLines();
                return true;
            }

            /// Emits any last line that had no trailing newline. Call once, after the request succeeds.
            public void Flush()
            {
                EmitWholeLines();
                if (pending.Count > 0) Emit(pending.ToArray(), pending.Count);
                pending.Clear();
            }

            private void EmitWholeLines()
            {
                int end;
                while ((end = pending.IndexOf((byte)'\n')) >= 0)
                {
                    var bytes = pending.GetRange(0, end).ToArray();
                    pending.RemoveRange(0, end + 1);
                    Emit(bytes, bytes.Length);
                }
            }

            private void Emit(byte[] bytes, int length)
            {
                var text = Encoding.UTF8.GetString(bytes, 0, length).TrimEnd('\r');
                if (text.Trim().Length > 0) line(text);
            }
        }
    }
}
