using System.Collections;
using UnityEngine;

namespace Studio.AnimationLab
{
    internal sealed class StageGuide
    {
        readonly AnimationStage stage;
        readonly StageControls controls;
        Coroutine tour;

        public StageGuide(AnimationStage stage, StageControls controls)
        {
            this.stage = stage;
            this.controls = controls;
        }

        public bool Running => tour != null;
        public ulong RunId { get; private set; }
        public bool Completed { get; private set; }

        public void Start(float duration)
        {
            Stop();
            unchecked { RunId++; }
            Completed = false;
            controls.Guide(true);
            tour = stage.StartCoroutine(Run(Mathf.Max(3, duration)));
        }

        public void Stop()
        {
            if (tour == null) return;
            if (stage.gameObject.activeInHierarchy) stage.StopCoroutine(tour);
            tour = null;
            controls.Guide(false);
        }

        IEnumerator Run(float seconds)
        {
            while (!stage.Ready) yield return null;
            stage.Show(StagePage.Crowd);
            yield return new WaitForSeconds(seconds * .14f);
            stage.SetCount(1000);
            yield return new WaitForSeconds(seconds * .10f);
            stage.Show(StagePage.Motion);
            stage.SetGait(1.6f);
            stage.Perform("talk");
            yield return new WaitForSeconds(seconds * .12f);
            stage.Perform("punch");
            yield return new WaitForSeconds(seconds * .10f);
            stage.Show(StagePage.Targets);
            yield return new WaitForSeconds(seconds * .15f);
            stage.Perform("feet-view");
            stage.Perform("move-step");
            yield return new WaitForSeconds(seconds * .16f);
            stage.Show(StagePage.Shape);
            stage.SetProportions(1, -1);
            yield return new WaitForSeconds(seconds * .12f);
            stage.Perform("turn");
            stage.Perform("shape-file");
            stage.SetProportions(-1, 1, stage.HasLeftLegAdjustment ? 1 : 0);
            yield return new WaitForSeconds(seconds * .11f);
            stage.Show(StagePage.Crowd);
            Completed = true;
            tour = null;
            controls.Guide(false);
        }
    }
}
