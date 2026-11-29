// The reserve bank's concepts and questions, written by Claude Opus 5.5 from the extracted text of
// content/ods-background.pdf. Each option is [text, whyWrong]; the key has whyWrong null. `source` is
// [page, start, end]: scripts/write-claude-bank.mjs slices the quote from the PDF's own text.
// Every worked answer is computed and asserted below.
import assert from "node:assert/strict";

const divisionsUntilAtMostOne = (k, b) => (k <= 1 ? 0 : 1 + divisionsUntilAtMostOne(k / b, b));
const factorial = (n) => (n <= 1 ? 1 : n * factorial(n - 1));
const choose = (n, k) => factorial(n) / (factorial(k) * factorial(n - k));

assert.equal(divisionsUntilAtMostOne(64, 2), 6);
assert.equal(divisionsUntilAtMostOne(8, 2), 3);
assert.equal(divisionsUntilAtMostOne(1024, 2) + 1, divisionsUntilAtMostOne(2048, 2));
assert.equal(5 - 1, 4); // 3^5 as b multiplied by itself x - 1 times
assert.equal(factorial(4), 24);
assert.equal(4 ** 4, 256);
assert.equal(1 + 2 + 3 + 4, 10);
assert.equal(choose(5, 2), 10);
assert.equal(choose(4, 0), 1);
assert.equal(choose(6, 2), choose(6, 4));
assert.equal(factorial(6) / factorial(5), 6);
assert.ok(15 * 16 > 2 * 16 * Math.log2(16)); // 240 > 128
assert.ok(15 * 1024 < 2 * 1024 * Math.log2(1024)); // 15,360 < 20,480
assert.equal(12 * (1 / 6), 2);
assert.equal(3 + 5, 8);
assert.equal(2 ** 8 - 1, 255);
assert.equal(Math.ceil(Math.log2(1_000_000)), 20);
assert.ok(2 ** 16 < 100_000);
assert.equal(100 * 5, 500);
assert.equal(360 / 12, 30);
assert.equal(360 / 120, 3);

export const CONCEPTS = [
  {
    id: "logarithms",
    title: "Logarithms",
    summary: "The base-b logarithm of k is the power b must be raised to to give k; informally, how many times k can be divided by b before reaching 1 or less.",
    buildsOn: [],
  },
  {
    id: "factorials-and-binomials",
    title: "Factorials and Binomials",
    summary: "n! counts the orderings of n distinct elements, and the binomial coefficient n choose k counts the subsets of size k of an n-element set.",
    buildsOn: [],
  },
  {
    id: "big-oh-notation",
    title: "Big-Oh Notation",
    summary: "Big-Oh notation describes running times up to constant factors and lower-order terms, so growth rates can be compared without machine-specific constants.",
    buildsOn: ["logarithms"],
  },
  {
    id: "expected-values",
    title: "Expected Values",
    summary: "A randomized structure's running time is a random variable; linearity of expectation and indicator variables make its expected value easy to compute.",
    buildsOn: ["factorials-and-binomials"],
  },
  {
    id: "word-ram-model",
    title: "Word-RAM Model",
    summary: "In the w-bit word-RAM model, basic operations on words take constant time, w is at least log n, and space is counted in words.",
    buildsOn: ["logarithms", "big-oh-notation"],
  },
  {
    id: "running-time-guarantees",
    title: "Running-Time Guarantees",
    summary: "Worst-case, amortized and expected running times are different kinds of guarantee, with worst-case the strongest.",
    buildsOn: ["big-oh-notation", "expected-values"],
  },
];

const L = "logarithms";
const F = "factorials-and-binomials";
const O = "big-oh-notation";
const E = "expected-values";
const W = "word-ram-model";
const R = "running-time-guarantees";

export const QUESTIONS = [
  // ---- Logarithms (p.1) ----
  {
    conceptId: L,
    n: 1,
    prompt: "Thinking of log₂ 64 as repeated division, how many times must 64 be divided by 2 before the result is at most 1?",
    options: [
      ["5", "Stops one division early, at 2, which is still greater than 1."],
      ["7", "Counts the starting value 64 as a step as well as each division."],
      ["6", null],
      ["32", "Halves 64 once and reports the result instead of counting divisions."],
    ],
    source: [1, "the number of times we have to divide k by b", "less than or equal to 1."],
  },
  {
    conceptId: L,
    n: 2,
    prompt: "When a running time is written with log n and no base, which base is meant?",
    options: [
      ["10", "Assumes the calculator convention, where an unmarked log is base 10."],
      ["2", null],
      ["e", "Confuses the unmarked log with the natural logarithm, which is written ln."],
      ["n", "Mistakes the argument of the logarithm for its base."],
    ],
    source: [1, "Most of the logarithms in this book are base", "(binary logarithms)."],
  },
  {
    conceptId: L,
    n: 3,
    prompt: "Binary search starts with 8 possible answers, and each comparison halves the possibilities. At most how many comparisons until at most one possible answer is left?",
    options: [
      ["7", "Assumes each comparison removes a single possible answer rather than half of them."],
      ["8", "Uses the number of possible answers itself as the count of comparisons."],
      ["4", "Adds an extra comparison after only one possible answer is left."],
      ["3", null],
    ],
    source: [1, "each comparison reduces the number of possible answers", "by a factor of 2."],
  },
  {
    conceptId: L,
    n: 4,
    prompt: "The number of possible answers to a binary search doubles from 1,024 to 2,048. How does the maximum number of comparisons change?",
    options: [
      ["It doubles", "Assumes the count grows in step with the size of the search space, as a linear scan's would."],
      ["It stays the same", "Treats binary search as taking a fixed number of comparisons whatever the input size."],
      ["It goes up by one", null],
      ["It goes up by 1,024", "Counts a comparison for every new possible answer, ignoring that each comparison discards half of them."],
    ],
    source: [1, "This is repeated until there is at most one possible answer.", "possible answer."],
  },
  {
    conceptId: L,
    n: 5,
    prompt: "Which statement describes log_b k?",
    options: [
      ["The number k divided by b", "Mixes up the logarithm with a single division by the base."],
      ["The value of b multiplied by itself k times", "Describes a power of b, which is the inverse of what is asked."],
      ["The value of k raised to the power b", "Swaps the roles of base and argument and computes a power."],
      ["The power x for which b to the x equals k", null],
    ],
    source: [1, "That is, the unique value x that satisfies", "satisfies"],
  },
  {
    conceptId: L,
    n: 6,
    prompt: "Computing 3⁵ as 3 multiplied by itself, how many multiplications are performed?",
    options: [
      ["4", null],
      ["5", "Counts the factors of 3 rather than the multiplication signs between them."],
      ["15", "Multiplies the base by the exponent instead of multiplying the base by itself."],
      ["243", "Gives the value of the power instead of the number of multiplications."],
    ],
    source: [1, "If x is", "multiplied by itself x − 1"],
  },

  // ---- Factorials and binomial coefficients (p.2 to 3) ----
  {
    conceptId: F,
    n: 1,
    prompt: "In how many different orders can 4 distinct books be placed on a shelf?",
    options: [
      ["256", "Lets the same book fill more than one position, as if repeats were allowed."],
      ["10", "Adds the numbers from one to four instead of multiplying them."],
      ["4", "Counts only which book goes first, ignoring how the rest can be arranged."],
      ["24", null],
    ],
    source: [2, "Factorials appear because n! counts", "distinct permutations,"],
  },
  {
    conceptId: F,
    n: 2,
    prompt: "What does Stirling's Approximation approximate?",
    options: [
      ["Euler's constant e", "e appears inside the approximation's formula, which is easy to mistake for what it approximates."],
      ["The factorial n!", null],
      ["The base-2 logarithm of n", "Associates any approximation involving n with logarithms; logarithms appear only in one of its forms."],
      ["The number of subsets of size k", "Mixes it up with the binomial coefficient, which is built from factorials but is a different quantity."],
    ],
    source: [2, "The quantity n! can be approximated", "Approximation:"],
  },
  {
    conceptId: F,
    n: 3,
    prompt: "A committee of 2 is chosen from 5 people, and the order of choosing does not matter. How many different committees are possible?",
    options: [
      ["10", null],
      ["20", "Treats choosing Ann then Bo as different from choosing Bo then Ann."],
      ["25", "Lets the same person be chosen twice, with five choices for each seat."],
      ["32", "Counts every possible subset of the 5 people, of any size."],
    ],
    source: [3, "the number of ways\nof choosing k distinct integers", "from the set"],
  },
  {
    conceptId: F,
    n: 4,
    prompt: "Which of these counts is a binomial coefficient rather than a factorial or something else?",
    options: [
      ["Ways to line up 8 runners at a start line", "All 8 runners are used and only their order changes, which is what a factorial counts."],
      ["Ways to rank the top 3 of 8 toppings in order", "Once the chosen toppings are put in order, the count is no longer a count of subsets."],
      ["Ways to pick 3 toppings from a menu of 8", null],
      ["Ways to form a 4-digit PIN where digits may repeat", "Digits can repeat in a PIN, so it is not a choice of distinct elements."],
    ],
    source: [3, "of subsets of an n element set that have size k, i.e.,", "the number of ways"],
  },
  {
    conceptId: F,
    n: 5,
    prompt: "How many subsets of size 0 does a set of 4 elements have?",
    options: [
      ["0", "Assumes that choosing nothing gives no subset at all, overlooking the empty set."],
      ["4", "Counts the subsets of size one, a different size."],
      ["16", "Counts all subsets of every size."],
      ["1", null],
    ],
    source: [2, "For the special case n = 0, 0! is", "defined as 1."],
  },
  {
    conceptId: F,
    n: 6,
    prompt: "Choosing which 2 of 6 friends go on a trip also decides which 4 stay at home. Which count is always equal to the number of ways to choose the 2?",
    options: [
      ["The ways to line up all 6 friends", "Counts orderings of the whole group, far more than the ways to choose a pair."],
      ["The ways to choose 2 from the 4 who stay", "Shrinks the set being chosen from, which changes the count."],
      ["The ways to choose the 4 who stay", null],
      ["Twice the ways to choose 1 of the 6", "Treats the two places as picked one at a time and adds them, which ignores how pairs form."],
    ],
    source: [3, "of subsets of an n element set that have size k", "size k"],
  },

  // ---- Big-Oh notation (p.3 to 6) ----
  {
    conceptId: O,
    n: 1,
    prompt: "What is the simplest big-Oh form of 7n log n + 4n + 50?",
    options: [
      ["O(n)", "Assumes the linear term dominates; for large n the other term outgrows it."],
      ["O(log n)", "Drops the factor n from the leading term along with the constants."],
      ["O(n² log n)", "Multiplies the terms together instead of keeping the fastest-growing one."],
      ["O(n log n)", null],
    ],
    source: [3, "We generally use asymptotic notation to simplify functions.", "simplify functions."],
  },
  {
    conceptId: O,
    n: 2,
    prompt: "Algorithm A runs in O(n) time and algorithm B in O(n log n) time. Which conclusion is justified?",
    options: [
      ["A will be faster once n is large enough", null],
      ["A is faster for every input size", "Ignores the constants: for small inputs the other algorithm can still win."],
      ["B wins for large n because log n grows slowly", "Reads the slow growth of log n as making n log n smaller than n."],
      ["Neither can be compared without timing tests", "Applies what holds for two equal big-Oh times to two different ones."],
    ],
    source: [5, "can be certain that the one with the smaller running time", "for large enough values of n."],
  },
  {
    conceptId: O,
    n: 3,
    prompt: "Two algorithms both run in O(n²) time. Timed on one laptop, the first is faster. What can be concluded?",
    options: [
      ["It is faster on every machine", "Treats one machine's timing as a property of the algorithm, though the constants change from machine to machine."],
      ["It has a smaller big-Oh running time", "Mixes up a measured speed-up with a different growth rate; both are still O(n²)."],
      ["The second must win for large n", "Assumes a timing win reverses at scale, which only a different big-Oh time could predict."],
      ["Only that it is faster on that laptop", null],
    ],
    source: [5, "Even if we make the effort to determine", "the machine we run our tests on."],
  },
  {
    conceptId: O,
    n: 4,
    prompt: "In T(n) = 2 log n + O(1), what does the O(1) stand for?",
    options: [
      ["Exactly one extra step", "Reads the 1 inside O(1) as a count of steps rather than as a constant bound."],
      ["Some function bounded by a constant", null],
      ["A term that grows like log n", "Treats the leftover term as the same size as the main term."],
      ["A term in some unnamed variable that grows without bound", "Takes the missing variable to mean the term can grow; with no variable it is bounded."],
    ],
    source: [4, "Since there is no", "arbitrarily large."],
  },
  {
    conceptId: O,
    n: 5,
    prompt: "Compare 15n and 2n log n (log base 2) at n = 16 and at n = 1,024. Which is correct?",
    options: [
      ["15n is larger at both sizes", "Compares only the constants 15 and 2 and forgets that log n keeps growing."],
      ["2n log n is larger at both sizes", "Assumes the faster-growing function is already ahead at small sizes."],
      ["15n is larger at 16; 2n log n is larger at 1,024", null],
      ["2n log n is larger at 16; 15n is larger at 1,024", "Swaps which function leads at small sizes and which leads at large sizes."],
    ],
    source: [6, "Analysis using", "told us that this would happen"],
  },
  {
    conceptId: O,
    n: 6,
    prompt: "Starting from O(log n) ⊂ O(n), multiplying both sides by n gives which inclusion?",
    options: [
      ["O(n log n) ⊂ O(n²)", null],
      ["O(n²) ⊂ O(n log n)", "Multiplying by a positive value keeps the direction of an inclusion; this reverses it."],
      ["O(n log n) ⊂ O(n)", "Multiplies only the left side by n."],
      ["O(n log n) ⊂ O(log n)", "Puts the factor n on the smaller set and takes it away from the larger one."],
    ],
    source: [4, "These inclusion relations can be multiplied", "they still hold."],
  },

  // ---- Expected values (p.6, 8, 9) ----
  {
    conceptId: E,
    n: 1,
    prompt: "A fair six-sided die is rolled 12 times. Using one indicator variable per roll, what is the expected number of sixes?",
    options: [
      ["3", "Treats each roll as a success half the time, as with a fair coin."],
      ["6", "Takes the number of faces as the expected count."],
      ["2", null],
      ["1/6", "Gives the chance for a single roll rather than the expected total over all rolls."],
    ],
    source: [8, "Suppose we toss a fair", "turns up as heads."],
  },
  {
    conceptId: E,
    n: 2,
    prompt: "Random variables X and Y are not independent, with E[X] = 3 and E[Y] = 5. What is E[X + Y]?",
    options: [
      ["15", "Multiplies the expectations, as if the question asked for the expected product."],
      ["It cannot be found without knowing how X and Y depend on each other", "Assumes linearity of expectation needs independence; the rule holds for any random variables."],
      ["4", "Takes the mean of the two expectations."],
      ["8", null],
    ],
    source: [8, "One of the most important properties of expected values", "linearity of\nexpectation."],
  },
  {
    conceptId: E,
    n: 3,
    prompt: "A randomized structure runs the same 1,000 operations twice on identical data, and the two running times differ. What explains this?",
    options: [
      ["The structure made different random choices in each run", null],
      ["The data must have been stored in a random order", "Places the randomness in the data, but the data were identical both times."],
      ["One of the operations must have given a wrong answer", "Confuses a change in time with a change in result."],
      ["The expected running time changed between the runs", "The expected value is a fixed property of the structure; it is the actual time that varies."],
    ],
    source: [6, "the same set of operations more than once", "different running times."],
  },
  {
    conceptId: E,
    n: 4,
    prompt: "A classmate claims: \"An expected running time assumes the operations arrive in a random order.\" Is the claim right?",
    options: [
      ["Yes: the expectation is taken over random inputs", "Assumes the average is over inputs, as in average-case analysis of a fixed algorithm."],
      ["No: the only randomness is the structure's own choices", null],
      ["Yes, but only for search operations", "Invents a split by operation type; the kind of operation does not change where the randomness comes from."],
      ["No: an expected running time involves no probability", "Overcorrects: an expected value is defined through probabilities."],
    ],
    source: [8, "the data stored in the structure, nor the sequence", "is random."],
  },
  {
    conceptId: E,
    n: 5,
    prompt: "What is an indicator random variable?",
    options: [
      ["A variable that records the probability of an event", "Confuses the variable with its expected value."],
      ["A variable that counts every event in a trial", "Mixes up one indicator with the sum of many indicators."],
      ["A variable that is 1 if an event occurs and 0 if not", null],
      ["A variable that can take any real value", "Treats it like a general random variable such as a running time."],
    ],
    source: [8, "These binary variables are useful when we want to count", "something"],
  },
  {
    conceptId: E,
    n: 6,
    prompt: "Why is the expected number of heads in k fair tosses easier to find with indicator variables than from the definition of expected value?",
    options: [
      ["It works out the chance of each exact head count first", "Describes the direct calculation from the definition, which needs binomial identities."],
      ["It assumes the tosses depend on one another", "Linearity of expectation makes no assumption about dependence, so this is not the reason."],
      ["It gives an estimate close to k/2, not the exact value", "The method gives the exact answer, not an estimate."],
      ["It adds one simple expectation per toss", null],
    ],
    source: [9, "This is a bit more long-winded, but", "non-trivial probabilities."],
  },

  // ---- The word-RAM model (p.9 to 10) ----
  {
    conceptId: W,
    n: 1,
    prompt: "With a word size of w = 8 bits, what is the largest integer one memory cell can represent?",
    options: [
      ["256", "Gives the number of distinct values instead of the largest value."],
      ["8", "Gives the number of bits rather than the largest value they can hold."],
      ["127", "Reserves a bit for a sign, but a cell holds the non-negative range starting at 0."],
      ["255", null],
    ],
    source: [9, "This implies that a memory cell can represent", "any\ninteger in the set"],
  },
  {
    conceptId: W,
    n: 2,
    prompt: "A structure stores n = 1,000,000 elements. Under the model's assumption on w, what is the smallest word size allowed?",
    options: [
      ["20 bits", null],
      ["7 bits", "Counts the decimal digits of a million instead of the bits needed."],
      ["1,000,000 bits", "Asks for one bit per element instead of enough bits to count them."],
      ["64 bits", "Picks a typical hardware word; the model sets only a lower bound tied to n."],
    ],
    source: [10, "This is a\nfairly modest assumption", "stored in the data structure."],
  },
  {
    conceptId: W,
    n: 3,
    prompt: "A structure keeps n elements of a generic type T in an array plus 3 extra words of bookkeeping. How much space does it use?",
    options: [
      ["n·w + 3 words", "Counts the bits in each element and calls them words."],
      ["n + 3 words", null],
      ["8n + 3 words", "Assumes each element takes 8 bytes and counts bytes as words."],
      ["3 words", "Leaves out the elements themselves."],
    ],
    source: [10, "we assume an element of type T occupies one word", "of memory."],
  },
  {
    conceptId: W,
    n: 4,
    prompt: "In the word-RAM model, which of these does NOT take constant time?",
    options: [
      ["Comparing two words with <", "Comparisons between words are among the basic operations the model charges as constant."],
      ["Reading a memory cell far from the last one read", "Assumes distant cells cost more to reach, but any cell is reached in the same time."],
      ["Allocating a block of n words", null],
      ["Taking the bitwise AND of two words", "Treats bitwise operations as slower than arithmetic, but they are basic word operations too."],
    ],
    source: [10, "takes O(k) time and returns a reference", "memory block."],
  },
  {
    conceptId: W,
    n: 5,
    prompt: "How much memory does a reference (a pointer) to a newly allocated block take?",
    options: [
      ["As many words as the block", "Confuses the pointer with the block it points to."],
      ["w words", "Mixes up the word size in bits with a count of words."],
      ["log n words", "Applies the bound on the word size as if it counted words."],
      ["One word", null],
    ],
    source: [10, "This reference is small", "single word."],
  },
  {
    conceptId: W,
    n: 6,
    prompt: "A design stores up to 100,000 elements on a machine with 16-bit words. Does it meet the model's assumption on w?",
    options: [
      ["Yes: 16 bits reach well past 100,000", "Overestimates the range of 16 bits; work out the largest count they hold."],
      ["Yes: the model assumes nothing about w", "Overlooks the one lower bound the model places on the word size."],
      ["No: 16 bits cannot count to 100,000", null],
      ["No: the model requires 64-bit words", "Invents a fixed word size; the model sets only a lower bound tied to n."],
    ],
    source: [10, "The only\nassumption we will make about w", "the lower-bound"],
  },

  // ---- Running-time guarantees (p.10 to 12) ----
  {
    conceptId: R,
    n: 1,
    prompt: "An operation has an amortized running time of 5 steps. A program performs 100 of these operations. What is guaranteed?",
    options: [
      ["No single operation takes more than 5 steps", "Treats an amortized bound as a worst-case bound on each operation."],
      ["Every operation takes exactly 5 steps", "Reads an upper bound on the average as a fixed cost for every operation."],
      ["The 100 operations take at most 500 steps in all", null],
      ["The total is about 500 steps with high probability", "Confuses amortized with expected: no randomness is involved in an amortized bound."],
    ],
    source: [11, "Amortized running times: If we say", "running time of"],
  },
  {
    conceptId: R,
    n: 2,
    prompt: "A gym membership costs either £40 every month or one payment of £360 for the year. What is the amortized monthly cost of paying once?",
    options: [
      ["£40", "Takes the price of the monthly plan instead of spreading the single payment."],
      ["£360", "Gives the cost in the month of the payment, its worst month."],
      ["£3", "Spreads the payment over 120 months, as in a ten-year mortgage, instead of 12."],
      ["£30", null],
    ],
    source: [11, "If we have enough cash on hand", "one payment of $120 000."],
  },
  {
    conceptId: R,
    n: 3,
    prompt: "A phone repair plan costs £8 a month; without it, the expected repair cost is £5 a month. Which statement is right?",
    options: [
      ["Going without costs less on average, but one month could cost far more than £8", null],
      ["Going without costs exactly £5 every month", "Reads an expected cost as the cost of every month."],
      ["The plan is the cheaper choice on average", "Compares the two monthly figures the wrong way round."],
      ["The two figures measure the same kind of cost, so the cheaper one is always better", "Forgets that the plan's fixed price is a worst-case cost while the other figure is an average."],
    ],
    source: [12, "Clearly, the $10 per month costs less in expectation", "much higher."],
  },
  {
    conceptId: R,
    n: 4,
    prompt: "A structure guarantees that every search, without exception, takes at most 20 steps. Which kind of guarantee is that?",
    options: [
      ["Amortized", "An amortized bound limits the total over a sequence, not each search on its own."],
      ["Worst-case", null],
      ["Expected", "No randomness or averaging appears in the guarantee."],
      ["Space complexity", "Mixes up time and memory: the bound counts steps, not words."],
    ],
    source: [11, "If a data structure operation has a worst-case running", "time of"],
  },
  {
    conceptId: R,
    n: 5,
    prompt: "Why might a designer accept an amortized or expected bound instead of a worst-case one?",
    options: [
      ["It is a stronger guarantee than a worst-case bound", "Reverses the ranking: worst-case guarantees are the strongest kind."],
      ["It removes the need to analyse running times", "An amortized or expected bound is still a running-time analysis."],
      ["It guarantees the structure answers correctly", "Correctness is taken as a given whichever kind of guarantee a structure has."],
      ["It often allows a simpler structure or a lower bound", null],
    ],
    source: [12, "At the very least, it is very often possible", "expected running times."],
  },
  {
    conceptId: R,
    n: 6,
    prompt: "A real-time controller needs every single operation to finish quickly. Structure A is worst-case O(log n) per operation; B is amortized O(log n). Which fits?",
    options: [
      ["B: amortized bounds are the stronger kind", "Reverses the ranking of the two kinds of guarantee."],
      ["Either: both bounds are O(log n)", "Looks only at the function inside the O and ignores what kind of guarantee it is."],
      ["A: its bound holds for each operation", null],
      ["B: some of its operations run faster", "Fast operations on average do not stop an individual one from being slow."],
    ],
    source: [11, "Worst-case running times: These are the strongest", "guarantees."],
  },
];
