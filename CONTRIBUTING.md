# Contributing

Thank you for helping with Americas Launcher. A few habits keep the work from colliding.

## Before you start

- **Look for the issue.** Search the [issues](https://github.com/isaac-btw/AmericasLauncher/issues) and the [open pull requests](https://github.com/isaac-btw/AmericasLauncher/pulls). If someone is already on it, help there.
- **Say that you are on it.** Comment on the issue (or open a draft pull request) and post the link in the Collaborator Sync channel on [Discord](https://discord.gg/NSMRVUbHmJ). `main` changes many times a day, so this is the only way others know.
- **No issue yet?** Open one first for anything bigger than a small fix, so the change can be agreed before it is written.

## The change

- **One fix per pull request.** Small pull requests are merged fast; a large one goes stale within hours here.
- **Start from the newest `main`** and rebase onto it before you open the pull request, and again when it shows conflicts.
- **Build it:** `dotnet build src/AmericasLauncher -c Release` must finish without errors. See [Building from source](README.md#building-from-source).
- **Run it.** Say in the pull request what you ran and what you did not.
- **Text the user sees** is English in the code. The translations are in `src/AmericasLauncher/Services/Localizer.*.cs`; say in the pull request when new text is English only.

## The pull request

- Write what was wrong and what the launcher does now, in words a user would use.
- Link the issue with `Fixes #123`, so it is closed when the pull request is merged.
- A change in what a button does (what it deletes, moves or resets) must be said plainly.

## Issues and discussions

- A bug or a request is an **issue**; a question is a **Q&A discussion**.
- When you see a post that is already answered, link the first thread or the [known issues](docs/known-issues.md) page instead of answering it again.
- An answer that many people need belongs in `docs/known-issues.md`: add it there in a pull request.
