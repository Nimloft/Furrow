# Contributing to Furrow

Furrow is a Windows client for Silo, forked from Silage. Work happens on `main`.

## Get the source

```sh
git clone https://github.com/minimalhandle/furrow.git
cd furrow
git switch -c your-change
```

For an existing checkout, commit your local work on a topic branch, then fetch
and update `main` with `git pull --ff-only origin main`. Start new work from
that updated branch. Submit a pull request targeting `main` with a description
of the change and its validation.

## Build and test

Prepare JDK 21 and bundled mpv as described in [docs/WINDOWS.md](docs/WINDOWS.md),
then use `scripts\windows\test-windows.cmd` and `scripts\windows\build-windows.cmd :app:run`.
Packaging and installer regression tests:

```sh
python -m unittest discover -s scripts/tests -v
bash scripts/tests/test-sign-release.sh
```

Keep server features in shared code and adapt desktop services where needed.
Preserve Windows D3D11 playback, and never commit credentials, personal
settings, extracted runtimes or dependency binaries.

## Releases

Update README, [docs/WINDOWS.md](docs/WINDOWS.md), [CHANGELOG.md](CHANGELOG.md) and
`packaging/release-notes.md` before tagging a release. Set
`-PappVersion=<version>` when packaging locally so the version shown in About
matches the filenames.

A `v<version>` tag on `main` runs `.github/workflows/release.yml`. It tests and
builds the Windows installer (`Furrow-Setup.exe`), signs `SHA256SUMS`, tests
installing, upgrading and uninstalling on Windows, and only then marks the
release Latest. The full procedure, keys and post-release checks are in
[docs/RELEASING.md](docs/RELEASING.md).

A local build alone does not publish a release.
