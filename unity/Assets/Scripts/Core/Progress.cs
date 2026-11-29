// Mirrors the student side of lib/schema.ts. Nothing here leaves the device except an
// EscalationReport, and only when the student exports it.
using System.Collections.Generic;
using Newtonsoft.Json;

namespace KnowledgeEmpire.Core
{
    /// <summary>
    /// ExplanationMatched is the answer to "Was that your thinking?" after a wrong answer:
    /// null for correct answers and until the student has answered. Confidence is a Unity-only extra:
    /// "guessing" when the student picked Guessing, absent (null) for Sure, so a Sure-only log is the old file.
    /// </summary>
    public sealed record Attempt(
        [property: JsonProperty("questionId")] string QuestionId,
        [property: JsonProperty("conceptId")] string ConceptId,
        [property: JsonProperty("chosenOptionId")] string ChosenOptionId,
        [property: JsonProperty("correct")] bool Correct,
        [property: JsonProperty("at")] string At,
        [property: JsonProperty("explanationMatched")] bool? ExplanationMatched,
        [property: JsonProperty("confidence", NullValueHandling = NullValueHandling.Ignore)] string? Confidence = null);

    /// <summary>Sure or Guessing, picked before the options unlock. Only "guessing" is ever written.</summary>
    public static class AttemptConfidence
    {
        public const string Sure = "sure";
        public const string Guessing = "guessing";

        public static bool IsGuessing(Attempt attempt) => attempt.Confidence == Guessing;
    }

    /// <summary>Raised when the offered explanation did not match the student's thinking.</summary>
    public sealed record Escalation(
        [property: JsonProperty("questionId")] string QuestionId,
        [property: JsonProperty("optionId")] string OptionId,
        [property: JsonProperty("note", NullValueHandling = NullValueHandling.Ignore)] string? Note,
        [property: JsonProperty("at")] string At,
        [property: JsonProperty("confidence", NullValueHandling = NullValueHandling.Ignore)] string? Confidence = null);

    /// <summary>The only thing that travels from student to lecturer, and only when the student sends it.</summary>
    public sealed record EscalationReport(
        [property: JsonProperty("campaignId")] string CampaignId,
        [property: JsonProperty("escalations")] IReadOnlyList<Escalation> Escalations);

    /// <summary>Everything the device remembers. Hex states are derived from attempts, never stored.</summary>
    public sealed record Progress(
        [property: JsonProperty("campaignId")] string CampaignId,
        [property: JsonProperty("attempts")] IReadOnlyList<Attempt> Attempts,
        [property: JsonProperty("escalations")] IReadOnlyList<Escalation> Escalations);

    public sealed record ConceptRecord(string ConceptId, int Attempts, int Wrong);

    public sealed record FollowUps(int Fixed, int Counted);

    /// <summary>
    /// Members are named as their wire strings, so ToString() and JSON both give "open" and so on.
    /// unavailable: fewer than Limits.MinQuestionsPerConcept approved questions.
    /// fogged: a concept it builds on is not cleared yet.
    /// open: playable, never attempted.
    /// contested: attempted, never answered correctly; a different question clears it.
    /// cleared: answered correctly at least once. Sticky: a later wrong answer in review never
    /// un-clears a hex or re-fogs the hexes that build on it.
    /// </summary>
    [JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
    public enum HexState
    {
        unavailable,
        fogged,
        open,
        contested,
        cleared,
    }
}
