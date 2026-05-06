# Tenex Distribution

Tenex is currently distributed as a Unity Package Manager Git package. The
repository root contains `package.json`, an Editor-only assembly definition, and
the Tenex editor code.

## Current Distribution Path

Install from Git:

```text
https://github.com/juliancoy/tenex.git
```

Pin a release by tag:

```text
https://github.com/juliancoy/tenex.git#v0.1.0
```

## Release Process

1. Update `package.json` with the next semantic version.
2. Commit the version change.
3. Tag the release with the matching version:

```bash
git tag v0.1.0
git push origin master --tags
```

4. GitHub Actions creates a draft GitHub Release and attaches a package zip.
5. Review the generated notes and publish the release manually.

The release workflow requires the Git tag to match `package.json` exactly. For
example, `package.json` version `0.1.0` must be released with tag `v0.1.0`.

## CI Policy

The lightweight CI checks are intentionally fast and conservative:

- validate `package.json`
- prevent Unity generated state and build artifacts from being tracked
- scan for obvious high-risk secret formats
- ensure the workflow leaves the checkout clean

Unity compile validation is not enabled yet because it requires a licensed Unity
runner setup and adds meaningful CI complexity. Use local Unity batchmode checks
before releases until the package has a stable test suite.

## Future Work

- Add Unity Test Framework edit-mode tests for provider catalog behavior,
  prompt/context assembly, patch parsing, and storage boundaries.
- Add licensed Unity batchmode CI with `game-ci/unity-test-runner` or an
  equivalent runner once edit-mode tests exist.
- Add a sample Unity project under `Samples~` that demonstrates opening Tenex,
  selecting a scene root, and configuring provider modes.
- Add `Documentation~` for package-manager-visible usage docs.
- Add changelog maintenance with `CHANGELOG.md` and include release highlights
  in GitHub Releases.
- Evaluate OpenUPM once package naming, tags, and public documentation settle.
- Evaluate Unity Asset Store distribution only after branding, licensing,
  onboarding, support docs, and commercial gateway flows are production-ready.
- Add stronger secret scanning with GitHub Advanced Security or an equivalent
  scanner if this repository becomes private/commercial infrastructure.
- Decide on package signing or provenance attestations if enterprise
  distribution becomes important.
- Add automated compatibility checks across supported Unity LTS/editor versions.
