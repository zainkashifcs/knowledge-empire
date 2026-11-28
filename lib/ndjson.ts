// Reads a newline-delimited JSON stream as it arrives, one parsed value per line.

function parseLine(line: string): unknown {
  try {
    return JSON.parse(line);
  } catch {
    throw new Error("The server sent a line that is not valid JSON.");
  }
}

export async function* readNdjson(stream: ReadableStream<Uint8Array>): AsyncGenerator<unknown> {
  const reader = stream.getReader();
  // stream: true holds back a multi-byte character split across chunks.
  const decoder = new TextDecoder();
  let buffered = "";
  try {
    while (true) {
      const { done, value } = await reader.read();
      buffered += done ? decoder.decode() : decoder.decode(value, { stream: true });
      const lines = buffered.split("\n");
      buffered = done ? "" : (lines.pop() ?? "");
      for (const line of lines) {
        if (line.trim() !== "") yield parseLine(line);
      }
      if (done) return;
    }
  } finally {
    reader.releaseLock();
  }
}
