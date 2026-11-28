import { describe, expect, it } from "vitest";
import { readNdjson } from "@/lib/ndjson";

function streamOf(chunks: Uint8Array[]): ReadableStream<Uint8Array> {
  return new ReadableStream({
    start(controller) {
      chunks.forEach((chunk) => controller.enqueue(chunk));
      controller.close();
    },
  });
}

async function collect(stream: ReadableStream<Uint8Array>): Promise<unknown[]> {
  const values: unknown[] = [];
  for await (const value of readNdjson(stream)) values.push(value);
  return values;
}

const bytes = (text: string) => new TextEncoder().encode(text);

describe("readNdjson", () => {
  it("parses lines split across chunks and skips blank lines", async () => {
    const values = await collect(streamOf([bytes('{"a":1}\n{"b"'), bytes(':2}\n\n'), bytes('{"c":3}')]));
    expect(values).toEqual([{ a: 1 }, { b: 2 }, { c: 3 }]);
  });

  it("keeps a multi-byte character that is split across chunks", async () => {
    const all = bytes('{"t":"café ✓"}\n');
    const cut = all.indexOf(0xc3) + 1; // between the two bytes of "é"
    const values = await collect(streamOf([all.slice(0, cut), all.slice(cut, cut + 3), all.slice(cut + 3)]));
    expect(values).toEqual([{ t: "café ✓" }]);
  });

  it("throws on a line that is not JSON", async () => {
    await expect(collect(streamOf([bytes("{oops}\n")]))).rejects.toThrow(/not valid JSON/);
  });
});
