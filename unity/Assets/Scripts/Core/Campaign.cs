// Mirrors lib/schema.ts. The contract between the two lanes: lecturer mode writes a Campaign,
// this client only reads one and keeps a Progress on the device.
using System.Collections.Generic;
using Newtonsoft.Json;

namespace KnowledgeEmpire.Core
{
    public static class Limits
    {
        /// <summary>Hexes sit in three rows of at most three (HexLayout); a campaign holds at most seven concepts.</summary>
        public const int MaxConcepts = 7;

        /// <summary>A hex is playable only once it has this many approved questions: one to attempt, one to clear a wrong answer.</summary>
        public const int MinQuestionsPerConcept = 2;
    }

    public sealed record Source(
        [property: JsonProperty("title")] string Title,
        [property: JsonProperty("attribution")] string Attribution,
        [property: JsonProperty("url", NullValueHandling = NullValueHandling.Ignore)] string? Url);

    /// <summary>WhyWrong is present on every wrong option, absent on the correct one, and never hints at the answer.</summary>
    public sealed record Option(
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("text")] string Text,
        [property: JsonProperty("whyWrong", NullValueHandling = NullValueHandling.Ignore)] string? WhyWrong);

    /// <summary>An approved question, as students see it. Options are stored in a fixed order; the player shuffles.</summary>
    public sealed record Question(
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("conceptId")] string ConceptId,
        [property: JsonProperty("prompt")] string Prompt,
        [property: JsonProperty("options")] IReadOnlyList<Option> Options,
        [property: JsonProperty("correctOptionId")] string CorrectOptionId,
        [property: JsonProperty("sourceQuote")] string SourceQuote,
        [property: JsonProperty("sourcePage")] int SourcePage,
        [property: JsonProperty("approvedBy")] string ApprovedBy,
        [property: JsonProperty("approvedAt")] string ApprovedAt,
        [property: JsonProperty("origin", NullValueHandling = NullValueHandling.Ignore)] string? Origin = null);

    /// <summary>Who wrote a question, as the web schema's originOf: absent means the generation pipeline.</summary>
    public static class QuestionOrigin
    {
        public const string GeminiRun = "gemini-run";
        public const string ClaudeBank = "claude-bank";
        public const string OpenRouterRun = "openrouter-run";
        public static readonly string[] All = { GeminiRun, ClaudeBank, OpenRouterRun };

        public static string Of(Question question) => question.Origin ?? GeminiRun;
    }

    /// <summary>BuildsOn names only concepts earlier in the campaign's list, which makes cycles impossible.</summary>
    public sealed record Concept(
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("title")] string Title,
        [property: JsonProperty("summary")] string Summary,
        [property: JsonProperty("buildsOn")] IReadOnlyList<string> BuildsOn);

    /// <summary>Read-aloud clips named by the web app's clipKey. This client reads the block and ignores it.</summary>
    public sealed record Narration(
        [property: JsonProperty("provider")] string Provider,
        [property: JsonProperty("voice")] string Voice,
        [property: JsonProperty("clips")] IReadOnlyList<string> Clips);

    public sealed record Campaign(
        [property: JsonProperty("version")] int Version,
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("title")] string Title,
        [property: JsonProperty("source")] Source Source,
        [property: JsonProperty("publishedBy")] string PublishedBy,
        [property: JsonProperty("publishedAt")] string PublishedAt,
        [property: JsonProperty("concepts")] IReadOnlyList<Concept> Concepts,
        [property: JsonProperty("questions")] IReadOnlyList<Question> Questions,
        [property: JsonProperty("narration", NullValueHandling = NullValueHandling.Ignore)] Narration? Narration);
}
