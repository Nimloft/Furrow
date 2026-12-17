# Releasing Furrow

## Who can release

Release tags (`v*`) should be protected by a repository ruleset (Settings,
Rules, Rulesets) that blocks creating, moving and deleting them for everyone
except the **Admin** role. Today that is `minimalhandle` only.

## Cutting a release

1. On `main`, update the `CHANGELOG.md` section, `packaging/release-notes.md`
   and the `0.X.Y-dev` default in `app/build.gradle.kts`, and commit. The
   release build takes its version from the tag.
2. Tag the merged commit and push the tag: `git tag vX.Y.Z && git push origin vX.Y.Z`.
   Push the tag only after the commit is on `main`, so the release describes
   the code users get.
3. The Windows job runs the standalone end-to-end suite before building the
   installer. Download the **furrow-end-to-end** artifact for its log. A timeout,
   failing assertion or missing completion marker blocks the release.
4. The sign job signs the checksums and verifies the signature with the bundled
   public key. The install-windows job checks the signed candidate on a clean
   runner, including upgrade, update verification, uninstall and retained settings.
5. Only then does the release job download that same candidate, recheck both
   installer hashes and publish. The promote job marks it **Latest** for the updater.

The standalone build accepts numeric X.Y.Z versions. Use the CI workflow's
manual run for a rehearsal without publication. If a test fails, inspect its
log and fix the problem before tagging a new candidate.

### After promote: smoke check

```sh
base=https://github.com/minimalhandle/Furrow/releases/latest/download
for f in Furrow-Setup.exe SHA256SUMS SHA256SUMS.sig; do
  curl -fsIL -o /dev/null -w "%{http_code} $f\n" "$base/$f"
done
```

Every line should print `200`. Then check Settings, About, Check now on an
installed copy of the previous version.

## Secrets

| Secret | Contents |
| --- | --- |
| `UPDATE_SIGNING_KEY` | Ed25519 private key (PKCS#8 PEM) that signs `SHA256SUMS` |

The matching public key is committed as `app/src/main/resources/update-key.pub`
and verified by the in-app updater.

## Generating keys

`scripts/release-keys.sh OUT_DIR` creates the key in a directory outside the
repo (mode 700) and refuses to overwrite existing files. It prints the
`gh secret set` command to run next.

## Backup

Back up the key directory offline, for example on an encrypted drive. The
private key is not recoverable from GitHub, since secrets are write-only.
Losing it means installed copies can no longer update themselves.

## Rotation

The public key is compiled into the app, so installed clients only trust the
old key. Ship a release signed with the old key that contains the new
`update-key.pub` first; only after users have updated, switch
`UPDATE_SIGNING_KEY` to the new private key. If the private key leaks, rotate
immediately and treat previously signed releases as untrusted.
