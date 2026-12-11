# SA Motion #13 package seal: offline diagnosis only

The exact inherited runner was reconstructed from Studio parent `45a17b79b87c349e444342d4b472400422960bf6` plus inert handoff commit `eae0cb22f4d0177b79c49df88ecb152c64f2aa28`. SHA-256 of the inert handoff is `a201c497215c7b43ddc7647dbfb62dc6153ed9c633423198fbf8c1140554d50f`; applied checker Git blob is `913e5767abeaac74b209941c9cd5cdade530f0d2`. Neither checker nor workflow was modified by this work.

Moment: an editor reports a failed package seal and the runner can explain whether it was a manifest root rewrite, a lock-only expansion, a modified pinned row, or unreadable evidence without retaining raw private paths or content. The one thing that cannot break: a diagnostic must never deem a mismatched package graph trustworthy.

`sa-motion13-a22-package-delta.patch.txt` adds only a standalone, Linux-only Python helper. SHA-256 `cfd1e67f6ca52733747f2b25ad4a720cf945f727b408bdfd9eac34c17d455840`. It adds only a 0600 sidecar to the requested receipts directory and rejects overwrite. It never reads editor logs or credentials; it emits hashes/read statuses, numeric counts, and tests against three literal public package identities from the reported result. Arbitrary names, paths, versions, origin URLs, exception messages, inputs, registry lists, and file contents are not copied. The static three-package witness is a redaction mechanism, not an allowlist for the gate.

## Manual rerun insertion (only if locally authorized; no dispatch)

Make the helper available at a locally reviewed path `$delta` outside the licensed working tree. In the already authorized local by-hand gate, just after the editor command and before the original seal/verify and project cleanup:

```bash
python3 "$delta" "$phase" "$project" "$work/$phase-packages-lock.json" \
    "$work/$phase-manifest.json" "$RECEIPTS/$phase-package-delta.json" ||
    printf 'Package-delta receipt unavailable for %s\n' "$phase" >&2
```

Keep this in the local by-hand run, not the hosted workflow or its upload glob. A sidecar `ok` only indicates readable JSON with a dependencies object, not valid dependency rows or a seal pass. Then run the original seal and verify sequence as written in the runner: verify runs only if seal returns success. The sidecar is evidence only and cannot grant a pass or change the closure. Missing/invalid snapshots are recorded, not substituted.

Only if the operator already has authorization to retain the raw material, preserve the exact four pre/post files before cleanup in a runner-private directory outside `RECEIPTS` and any upload glob (directory 0700, files 0600; don't retain symlinks). Do not publish them or echo their local locations. Public/shared receipts get only the separate redacted JSON. Without a permitted private exact diff, the sidecar diagnoses shape but cannot approve a closure change. No action needed or authorized on the licensed branch. Do not add a heuristic "three usual Unity packages" exception.

## Offline replay

The offline replay uses an untouched exact checker and a new scratch fixture directory per run. The runner output is saved in `sa-motion13-a22-package-delta-proof.txt`. The before files came from exact `prepare` with public Studio manifest/lock pins, exact public SA/Motion package/sample files and an initialized UAL package manifest stub with no dependencies. The generated package baseline was 8 manifest roots and 37 lock rows. The stub only serves the closure fixture: there are no licensed archives, models, import provenance, editor, or sample-test results in the test. The inherited seal never accepts any fixture as native evidence, including unchanged packages without the licensed asset bytes.

15/15 receipts checked. Direct+transitive addition blocked on manifest; lock-only 37→40 blocked on package set; four changes to existing sealed fields blocked on unpinned resolution; shape, missing, malformed, symlink and oversized negatives preserved failure. Clean semantic format/depth controls reach (and intentionally fail) later licensed asset verification. All hashable files independently re-hashed, exclusive receipt writes checked, private canaries absent.

Two clean checks: the exact checker emits byte-identical output and blocked verdict before vs. after the helper on unchanged generated package files, since licensed assets are absent. An isolated model substitutes synthetic matching asset pins in memory (loaded checker source unchanged); the real seal function accepts before and after the helper in that model. Neither is a licensed pass.

## Still local

Run with the exact licensed a22, pinned private Humanoid Clips archive, existing runner locks and clean isolated workspace. Capture the sidecar before every cleanup. Review the actual live pre/post results to say what changed; simulated package additions and the earlier editor log cannot settle the rewrite or justify a new pin. The independent builder active-scene failure, isolated back-down get-up failure (despite Studio gate pass), and the two UAL compiler warnings remain separate blockers.

## Active-scene fixture, separately

The exact test exits at the pre-build boolean assertion before direct BuildUal or Prebuild. The receipt lacks the actual active handle at that instant. `sa-motion13-a22-active-scene.patch.txt` changes only the fixture: skip a redundant switch if the dirty untitled scene is already active, then check the actual active handle. No saved-scene fallback. The existing dirty/two-scene and post-build assertions remain. A Release .NET 10.0.404 model using the exact pre/post guards went **3/8 to 8/8**. Removing the state assertion gave 5/8; removing the switch gave 4/8. This is not a Unity reproduction. If the fixture still fails, record target and active scene IDs, loaded/dirty state and setter result across the additive sentinel open and across the builder's restore/close, with no local paths.

## Analyzer candidate, separately

`sa-motion13-a22-manual-statics.patch.txt` adds Unity's documented `NoAutoStaticsCleanup` to the only diagnosed field, `ReactionsDemo.activeDemo`. Keep the existing manual ownership release and subscription, physics and frame-setting restoration. Generated field clearing alone would not release these resources. See [Unity's diagnostics](https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/code-reload-serialization/code-reload/code-reloading-editor/domain-reloading). A .NET 10.0.404 portable replay of the exact Start and ReleaseScope methods with inert dependencies passed 17 checks including initial claim, duplicate rejection, rollback, release idempotency and replacement after a restore exception; removing the marker failed its metadata check. The replay did not run Unity's analyzer. Verify zero UAL warnings at a22, then two Play→Stop cycles without code reload, including scene reload off if supported, plus scope contention and unload. Check resource restoration, not only a null-looking Unity reference.

## Back-down discrepancy, separately

The two licensed results used different com.sa.unity source, `3bff4ba2` isolated versus `aca38e50` Studio (20 commits, identical package.json); the isolated generated 37 lock entries match the shared fields in Studio's committed 90. The three logged Linux packages already appear at 1.1.1 in Studio's source lock. Eight offline comparison controls checked these claims, including deliberate version/dependency substitutions. This does not establish the actual post-import package diff or the cause of either run's behavior.

First recover the existing passing and failing NUnit case plus relevant redacted editor excerpts. Then use the same test filter and a fresh context to change only the com.sa.unity pin, then the harness context. Record actual normalized dependency provenance, scene-scoped fixture and clip IDs, accepted hit count, effective ECS fixed step and elapsed ticks, first recovery-mode decision and settled torso/pelvis agreement with clip frame zero. Keep the hit and fit thresholds unchanged. Failure to observe GetUp is not evidence of any one internal rejection.

No runtime or licensed workflow branch changed. Every candidate is inert and separate. Do not repin, treat the package summary as an allowlist, run without the existing locks, or merge on these offline receipts.
