// Editor-only test hooks, so states can be exercised before the question panel (M3) exists.
// Call them with `unity command script eval`, e.g.
//   KnowledgeEmpire.Game.EditorHooks.UseSaveFolder(@"C:\scratch\saves");   (before entering Play mode)
//   KnowledgeEmpire.Game.EditorHooks.AnswerSelected(true);                 (in Play mode)
// None of this is compiled into a player build.
#if UNITY_EDITOR
using System;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEditor;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class EditorHooks
    {
        private const string SaveKey = "KnowledgeEmpire.SaveFolder";
        private const string CampaignKey = "KnowledgeEmpire.CampaignPath";

        /// <summary>Kept in SessionState, so it survives entering Play mode and recompiles until the Editor closes.</summary>
        public static string SaveFolderOverride => SessionState.GetString(SaveKey, "");

        public static string CampaignOverride => SessionState.GetString(CampaignKey, "");

        /// <summary>Points saves at a scratch folder ("" goes back to Application.persistentDataPath).</summary>
        public static void UseSaveFolder(string folder) => SessionState.SetString(SaveKey, folder);

        /// <summary>Loads this campaign file instead of StreamingAssets/campaign.json ("" goes back).</summary>
        public static void UseCampaign(string path) => SessionState.SetString(CampaignKey, path);

        /// <summary>Editor only: the folder the start screen lists campaign files from ("" resets to Documents and the exe folder).</summary>
        public static void UseCampaignFolder(string folder) => SessionState.SetString(CampaignFolderKey, folder);

        public static string CampaignFolderOverride => SessionState.GetString(CampaignFolderKey, "");

        private const string CampaignFolderKey = "KnowledgeEmpire.CampaignFolderOverride";

        /// <summary>Records a right (or wrong) answer to the selected tile's next question.</summary>
        public static string AnswerSelected(bool correct)
        {
            var (boot, map) = Find();
            if (boot.Campaign == null || boot.Progress == null || map.Selected == null) return "nothing selected";
            var question = ProgressRules.NextQuestion(boot.Campaign, map.Selected, boot.Progress.Attempts);
            if (question == null) return "no question";
            var option = correct ? question.CorrectOptionId : question.Options.First(o => o.Id != question.CorrectOptionId).Id;
            boot.RecordAttempt(new Attempt(question.Id, question.ConceptId, option, correct, GameClock.Stamp(), null));
            return $"{(correct ? "right" : "wrong")} on {question.ConceptId}";
        }

        /// <summary>Records a right answer to a concept's next question, stamped with the given ISO time.</summary>
        public static string AddRight(string conceptId, string isoTime)
        {
            var (boot, _) = Find();
            if (boot.Campaign == null || boot.Progress == null) return "no campaign";
            var question = ProgressRules.NextQuestion(boot.Campaign, conceptId, boot.Progress.Attempts);
            if (question == null) return "no question";
            boot.RecordAttempt(new Attempt(question.Id, conceptId, question.CorrectOptionId, true, isoTime, null));
            return $"right on {question.Id} at {isoTime}";
        }

        /// <summary>Moves "now" for stamping and revisits (ISO time; "" is the real clock) and rechecks the revisit markers.</summary>
        public static string SetNow(string isoTime)
        {
            GameClock.Override = isoTime == "" ? null : DateTimeOffset.Parse(isoTime, System.Globalization.CultureInfo.InvariantCulture);
            var (_, map) = Find();
            map.RefreshRevisit();
            return $"now={GameClock.Now:o} revisit={map.RevisitLine ?? "none"}";
        }

        /// <summary>Empties the student's log and ends any rival game, deleting its file, so no stale rival state outlives the reset.</summary>
        public static void ResetProgress()
        {
            var (boot, _) = Find();
            boot.ResetProgress();
            var rival = UnityEngine.Object.FindAnyObjectByType<RivalGame>();
            if (rival != null) rival.Stop();
            if (boot.Campaign != null) new RivalStore(Bootstrap.SaveFolder()).Delete(boot.Campaign.Id);
        }

        /// <summary>Jumps the running rival game's active play time (VS Rival mode only).</summary>
        public static string SetRivalElapsed(double seconds)
        {
            var rival = UnityEngine.Object.FindAnyObjectByType<RivalGame>();
            if (rival == null || !rival.Running) return "no rival game running";
            rival.SetElapsed(seconds);
            return DescribeRival();
        }

        public static string DescribeRival()
        {
            var rival = UnityEngine.Object.FindAnyObjectByType<RivalGame>();
            if (rival == null || !rival.Running || rival.State == null) return "no rival game running";
            var s = rival.State;
            return $"rival {rival.Save!.Difficulty} seed={rival.Save.Seed} elapsed={rival.Save.ElapsedSeconds:F1} claimed=[{string.Join(",", s.Claimed)}] working={s.WorkingOn} next={s.NextAttemptAt:F1}";
        }

        public static string Move(string direction)
        {
            Find().Map.Move((Direction)Enum.Parse(typeof(Direction), direction, true));
            return Describe();
        }

        public static string Cycle(int step)
        {
            Find().Map.Cycle(step);
            return Describe();
        }

        public static void Choose() => Find().Map.Choose();

        /// <summary>One line: each state, where the scholar is, what is selected, and whether it is still animating.</summary>
        public static string Describe()
        {
            var (_, map) = Find();
            var states = string.Join(", ", map.States.Select(p => $"{p.Key}={p.Value}{(map.TierOf(p.Key) > Tier.none ? "/" + map.TierOf(p.Key) : "")}"));
            return $"{states} | scholar={map.ScholarOn} | selected={map.Selected} | animating={map.Animating}";
        }

        private static (Bootstrap Boot, MapView Map) Find()
        {
            var boot = UnityEngine.Object.FindAnyObjectByType<Bootstrap>();
            var map = UnityEngine.Object.FindAnyObjectByType<MapView>();
            if (boot == null || map == null) throw new InvalidOperationException("Enter Play mode on the Map scene first.");
            return (boot, map);
        }
    }
}
#endif
