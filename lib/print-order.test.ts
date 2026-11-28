import { describe, expect, it } from "vitest";
import { orderForPrint } from "./print-order";

describe("orderForPrint", () => {
  const options = Object.freeze(["a", "b", "c", "d"]);

  it("keeps a stable permutation for the same question", () => {
    const order = orderForPrint("arrays-1", options);
    expect(orderForPrint("arrays-1", options)).toEqual(order);
    expect(order.toSorted()).toEqual(options);
  });

  it("varies the printed position of a key in the same source position", () => {
    const positions = ["arrays-1", "arrays-2", "arrays-3", "lists-1", "lists-2"].map(
      (id) => orderForPrint(id, options).indexOf("a"),
    );
    expect(new Set(positions).size).toBeGreaterThan(1);
  });
});
