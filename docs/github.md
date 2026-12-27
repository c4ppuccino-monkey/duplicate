# Publish the source to GitHub

## Local repository with a commit on main

Create an [empty GitHub repository](https://github.com/new) without initializing any files. From the folder containing the local commit, check the branch, working tree and remotes. Replace the URL below with yours. Use these commands when the branch is `main` and no remote is configured.

```bash
git status -sb
git log -1 --oneline
git remote -v
git remote add origin https://github.com/OWNER/REPOSITORY.git
git push -u origin main
```

## Extracted ZIP without Git history

Only use these steps when starting from a source ZIP without a local repository.

1. Sign in to GitHub and [create an empty repository](https://github.com/new). Choose the owner and visibility. Leave README, license and .gitignore initialization unchecked. Copy the HTTPS clone URL.
2. Install [Git](https://git-scm.com/downloads). Open PowerShell or Bash inside the extracted folder containing `DuplicateFinder.slnx`. Do this before adding any private configuration or test files.

   ```bash
   git init -b main
   git add .gitattributes .gitignore AGENTS.md README.md DuplicateFinder.slnx backend frontend tests docs scripts/demo-db.sh compose.yaml start.sh
   git update-index --chmod=+x start.sh
   git diff --cached --stat
   git diff --cached
   ```

3. Review the staged content. Only include source, tests, documentation, the dependency lockfile and setup files. Exclude credentials, private paths, local configuration, build outputs, personal files, scan exports and database files. Use `git rm --cached -- "path-to-file"` to unstage an unwanted new file while keeping it locally.
4. Replace the example URL with your own and run the following. Use your Git credential manager when prompted. Never put a token in the URL.

   ```bash
   git commit -m "Add Duplicate File Finder and Windows and Linux setup guides"
   git remote add origin https://github.com/OWNER/REPOSITORY.git
   git push -u origin main
   ```

5. Open the repository in GitHub. Check the README links and confirm that the frontend and backend folders are present. The repository shares the source. Each user runs the app locally.
