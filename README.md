# Git Worktree Review Utility

A .NET 9 WinUI 3 desktop app (Windows App SDK) for creating and removing Git worktrees used during code review.

This utility helps developers review branches without switching away from their current working branch. It creates a separate Git worktree for the branch being reviewed, opens it in a configured editor such as VS Code or Windsurf, and later removes the worktree when the review is complete.

---

## Features

- Select a configured repository from `repos.json`, or browse to any local Git repository for the session.
- Enter the branch to review and choose where the worktree is created (suggested automatically, editable, or picked with a folder browser).
- See every extra worktree for the selected repository with its branch, clean/dirty status, and last-modified time.
- Remove a single worktree, the selected ones, or all of them at once.
- Fetch the configured main branch and selected source branch from `origin`.
- Create a review worktree from the remote source branch.
- Open the created worktree in the configured review tool, usually VS Code or Windsurf.
- Remove review worktrees with `git worktree remove --force`.
- Delete only local branches that start with `review/`.
- Keep the main repository branch unchanged.
- Support dry-run mode.
- Detect dirty worktrees before removal.
- Show all Git commands and their output in the Output panel.

---

## Why This Tool Exists

When reviewing pull requests or feature branches, developers often need to check out another branch. Doing that inside the main repository can be disruptive because:

- your current branch may have uncommitted work
- switching branches can fail because of local changes
- long branch names can create messy folder names
- cleanup of temporary review branches and worktrees can be repetitive
- opening the correct review folder manually takes extra steps

This utility solves that by using `git worktree`.

It creates a separate working folder for the review branch while leaving your main repository untouched.

---

## Requirements

### Windows

- Windows 10 1809 (build 17763) or later
- .NET 9 SDK (the Windows App SDK runtime is bundled in the build output)
- Git for Windows
- VS Code or Windsurf
- Git Credential Manager configured if using HTTPS remotes

Check your setup:

```powershell
dotnet --version
git --version
where code
where code.cmd
where windsurf
where windsurf.cmd
```

---

## Configuration Files

The app reads repository settings from:

```text
repos.json
```

The project file copies `repos.json` to the output directory during build.

Recommended professional pattern:

```text
repos.json          local machine config, ignored by Git
repos.sample.json   safe example config, committed to GitHub
```

Do not commit your real `repos.json` because it may contain:

- local machine paths
- usernames
- company repository names
- internal folder structures
- editor-specific paths

---

## Create Local Config

Copy the sample config into a real local config file.

```powershell
copy repos.sample.json repos.json
```

Then edit `repos.json` with your real local repository paths.

---

## Example `repos.json`

### VS Code

```json
{
  "Repositories": [
    {
      "Name": "Example Repo",
      "Path": "C:\\Develop\\example-repo",
      "MainBranch": "main",
      "WorktreeRoot": "C:\\Develop",
      "ReviewCommand": "cmd.exe",
      "ReviewArguments": [
        "/c",
        "code.cmd",
        "-n",
        "."
      ],
      "GitCommandOptions": {
        "TimeoutSeconds": 300,
        "DisableTerminalPrompt": true,
        "EnableTrace": false
      }
    }
  ]
}
```

### Windsurf

```json
{
  "Repositories": [
    {
      "Name": "Example Repo",
      "Path": "C:\\Develop\\example-repo",
      "MainBranch": "main",
      "WorktreeRoot": "C:\\Develop",
      "ReviewCommand": "cmd.exe",
      "ReviewArguments": [
        "/c",
        "windsurf.cmd",
        "."
      ],
      "GitCommandOptions": {
        "TimeoutSeconds": 300,
        "DisableTerminalPrompt": true,
        "EnableTrace": false
      }
    }
  ]
}
```

If `code.cmd` or `windsurf.cmd` is not found, use the full path.

Example:

```json
"ReviewArguments": [
  "/c",
  "C:\\Users\\YourUserName\\AppData\\Local\\Programs\\Microsoft VS Code\\bin\\code.cmd",
  "-n",
  "."
]
```

---

## Config Fields

### `Name`

Display name shown in the Repository list.

```json
"Name": "Example Repo"
```

### `Path`

The path to the main repository.

```json
"Path": "C:\\Develop\\example-repo"
```

The app runs Git commands from this repository path.

### `MainBranch`

The branch to fetch before creating the worktree.

```json
"MainBranch": "main"
```

This may also be `master`, `develop`, or another branch depending on your repository.

The app does not switch to this branch. It only fetches the latest remote reference.

### `WorktreeRoot`

The folder where review worktrees will be created.

```json
"WorktreeRoot": "C:\\Develop"
```

### `ReviewCommand`

The command used to open the created worktree.

```json
"ReviewCommand": "cmd.exe"
```

### `ReviewArguments`

Arguments passed to the review command.

VS Code new-window example:

```json
"ReviewArguments": [
  "-n",
  "."
]
```

The `.` means open the current worktree folder.

On Windows, using `cmd.exe` is often more reliable:

```json
"ReviewCommand": "cmd.exe",
"ReviewArguments": [
  "/c",
  "code.cmd",
  "-n",
  "."
]
```

### `GitCommandOptions`

Controls Git command behavior.

```json
"GitCommandOptions": {
  "TimeoutSeconds": 300,
  "DisableTerminalPrompt": true,
  "EnableTrace": false
}
```

#### `TimeoutSeconds`

Maximum time allowed for a Git command before the app stops waiting.

#### `DisableTerminalPrompt`

When `true`, the app sets:

```text
GIT_TERMINAL_PROMPT=0
```

This prevents Git from silently waiting for username or password input.

Use `true` for normal usage.

Use `false` temporarily if you need Git to prompt for credentials.

#### `EnableTrace`

When `true`, the app sets:

```text
GIT_TRACE=1
GIT_TRACE_PERFORMANCE=1
GIT_CURL_VERBOSE=1
```

Use this only when troubleshooting Git authentication, remote, or network issues.

---

## Running the App

Build the project (the default platform is x64; pass `-p:Platform=ARM64` for ARM devices):

```powershell
dotnet build -c Release
```

Run the app:

```powershell
dotnet run
```

or start the built executable directly:

```text
bin\x64\Release\net9.0-windows10.0.19041.0\win-x64\GitWorkTreeUtility.exe
```

The app reads `repos.json` from the folder that contains the executable. The build copies it there.

Publish the project (output: `bin\x64\Release\net9.0-windows10.0.19041.0\win-x64\publish\`, requires the .NET 9 Desktop Runtime on the target machine):

```powershell
dotnet publish -c Release
```

---

## Typical Workflow

1. Start the app. Repositories from `repos.json` are validated and appear in the **Repository** list. Validation details are written to the **Output** panel.
2. Pick a repository, or click **Browse...** to use any local Git repository for this session.
3. Under **Set up a review worktree**, enter the branch to review, for example `feature/ABC-123-long-name`.
4. Check the **Worktree location**. A path is suggested from `WorktreeRoot`. You can edit it or click **Browse...** to choose a different parent folder.
5. Click **Create worktree**. The app fetches the main branch and the source branch, creates the worktree on a `review/*` branch, then starts a Devin review in a terminal tab if **Start Devin review** is checked (see [Devin Review](#devin-review)). Tick **Open in editor** to also open the folder in your editor.
6. When the review is done, remove worktrees from the **Existing worktrees** list: **Remove** on a row, **Remove selected** for checked rows, or **Remove all**.

---

## Devin Review

After creating a worktree, the app can start a Devin review automatically. With **Start Devin review** checked (the default), it:

1. Writes a review prompt to `%TEMP%\GitWorktreeReview\prompts\<worktree-folder>.md`. The prompt is kept outside the worktree so it never shows up in the diff.
2. Opens a Windows Terminal tab in the new worktree running the Devin CLI with `--prompt-file`. If Windows Terminal isn't installed, it uses a `cmd.exe` window instead.

The default prompt tells Devin to use the `review-mr` skill and gives it the review branch, the source branch and the base branch (`origin/<MainBranch>`), so the skill doesn't have to guess the MR target. The session stays interactive, so you can ask follow-up questions in the same tab.

To review an existing worktree again, click **Review** on its row. The source branch is read from the worktree's upstream.

Optional settings go in a top-level `Devin` section of `repos.json`:

```json
"Devin": {
  "Path": null,
  "PermissionMode": null,
  "ReviewPrompt": null
}
```

- `Path`: path to `devin.exe`. When empty, the CLI bundled with Devin Desktop is used (`%LOCALAPPDATA%\Programs\Devin\resources\app\extensions\windsurf\devin\bin\devin.exe`). Environment variables are expanded.
- `PermissionMode`: passed as `--permission-mode`, for example `normal` or `smart`. When empty, the CLI default is used.
- `ReviewPrompt`: your own prompt template. Available placeholders: `{repoName}`, `{worktreePath}`, `{reviewBranch}`, `{sourceRef}`, `{baseRef}`.

---

## Dry-Run Mode

Use the **Dry run** toggle to turn dry-run mode on for the current app session.

When dry-run mode is on, the window title shows `[DRY RUN]`. The app writes the commands it would run to the Output panel, but it does not run any Git command that changes something and does not open VS Code or Windsurf. Read-only commands such as listing worktrees still run.

Example:

```text
[DRY RUN] git fetch --verbose --progress --prune origin +refs/heads/main:refs/remotes/origin/main
[DRY RUN] git worktree add -b review/my-repo-review-ju C:\Develop\my-repo-review-ju origin/feature/ju
```

Dry-run mode is not written to `repos.json`.

---

## Worktree Naming

Worktree folders use the repository folder name plus a short branch name:

```text
<repo-folder-name>-review-<shortBranch>
```

Example:

```text
modernization-unified-masthead-review-ju
```

If the folder already exists, the app appends a number:

```text
modernization-unified-masthead-review-ju-2
```

Folder names are sanitized for Windows paths.

---

## Dirty Worktree Protection

Before removing a worktree, the app checks:

```bash
git -C <worktreePath> status --porcelain
```

If uncommitted changes exist, the confirmation dialog lists the changed files. **Remove** stays disabled until you tick **Discard these uncommitted changes**.

Cancelling the dialog leaves the worktree untouched.

---

## Removal Safety

Worktree removal uses:

```bash
git worktree remove --force <worktreePath>
```

After removal, the app deletes the local branch only when the branch name starts with:

```text
review/
```

Non-review branches are never deleted by the cleanup step.

Important:

```text
git worktree remove --force
```

can discard uncommitted changes inside the worktree being removed.

Always check the warning before confirming removal.

---

## Git Commands Used

When creating a worktree, the app runs commands similar to:

```bash
git fetch --verbose --progress --prune origin +refs/heads/main:refs/remotes/origin/main
git fetch --verbose --progress --prune origin +refs/heads/feature/ju:refs/remotes/origin/feature/ju
git worktree add -b review/example-repo-review-ju <worktreePath> origin/feature/ju
```

When removing a worktree, the app runs commands similar to:

```bash
git -C <worktreePath> status --porcelain
git worktree remove --force <worktreePath>
git branch -D review/example-repo-review-ju
git worktree prune --verbose
```

---

## Recommended `.gitignore`

Use a `.gitignore` file to avoid committing build output and local config.

```gitignore
bin/
obj/
.vs/
.vscode/
*.user
*.suo

# Local machine config
repos.json

# Safe public sample config
!repos.sample.json
```

For .NET projects, you can generate a starter `.gitignore` with:

```bash
dotnet new gitignore
```

Then add the `repos.json` rule manually.

---

## Troubleshooting

### Git fetch fails or hangs

First verify Git works outside the app.

```powershell
cd C:\Develop\example-repo
git fetch --verbose --progress origin
```

If this fails, the issue is with Git authentication, network, VPN, or remote configuration.

Check your remote:

```bash
git remote -v
```

If you use HTTPS, verify Git Credential Manager or your credential store is configured.

```powershell
git credential-manager --version
git config --global credential.helper manager
```

If you use SSH, test:

```bash
ssh -T git@github.com
```

or your organization’s Git host.

---

### VS Code does not open on Windows

Check:

```powershell
where code
where code.cmd
```

If found, use `cmd.exe` and `code.cmd` in `repos.json`.

Example:

```json
"ReviewCommand": "cmd.exe",
"ReviewArguments": [
  "/c",
  "code.cmd",
  "-n",
  "."
]
```

If needed, use the full path to `code.cmd`.

---

### Windsurf does not open on Windows

Check:

```powershell
where windsurf
where windsurf.cmd
```

Then update `repos.json` accordingly.

Example:

```json
"ReviewCommand": "cmd.exe",
"ReviewArguments": [
  "/c",
  "windsurf.cmd",
  "."
]
```

---

### Worktree removal fails

Close any editor, terminal, or running process inside the worktree folder.

Then try again.

Windows can block folder deletion if a process is currently using the folder.

Also make sure the utility itself is not running from inside the worktree being deleted.

Recommended layout:

```text
C:\Develop
├── WorktreeReviewTool
├── example-repo
└── example-repo-review-ju
```

---

## Publishing to GitHub

Before pushing this project to GitHub, make sure:

```text
repos.json is not committed
repos.sample.json is committed
bin/ is not committed
obj/ is not committed
README.md is updated
LICENSE exists if the project is public
```

Check Git status:

```bash
git status
```

If `repos.json` is staged accidentally, unstage it:

```bash
git restore --staged repos.json
```

Recommended first commit:

```bash
git add .
git commit -m "Initial release of Git Worktree Review Utility"
```

Then connect to your GitHub repository:

```bash
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/git-worktree-review-utility.git
git push -u origin main
```

---

## Development

Build:

```bash
dotnet build
```

Run:

```bash
dotnet run
```

Clean:

```bash
dotnet clean
```

Publish release build:

```bash
dotnet publish -c Release
```

---

## Future Improvements

Possible future improvements include:

- repository search/filter
- worktree search/filter
- support for more editors
- unit tests for branch name sanitization
- unit tests for Git worktree parsing
- automatic cleanup of stale worktrees
- configurable worktree naming templates

---

## License

# Git Worktree Review Utility

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)