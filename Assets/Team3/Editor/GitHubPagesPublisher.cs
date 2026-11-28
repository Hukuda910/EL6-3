using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace Team3.EditorTools
{
    /// <summary>
    /// WebGL 版（プレイヤー用）を GitHub Pages（gh-pages ブランチ）へ公開する。
    ///
    /// ・Builds/gh-pages に gh-pages ブランチの git worktree を作り、そこへビルドをコピーして push する
    /// ・ビルドのたびに履歴が増えて重くならないよう、gh-pages は常に 1 コミットだけにして強制 push する
    /// ・初回のみ GitHub のリポジトリ設定 Settings > Pages で「Deploy from a branch: gh-pages / (root)」を選ぶ
    /// </summary>
    public static class GitHubPagesPublisher
    {
        private const string Branch = "gh-pages";
        private const string WorktreeDir = "Builds/gh-pages";
        private const string WebGLDir = "Builds/WebGL";

        [MenuItem("Team3/Build/Publish WebGL to GitHub Pages", priority = 200)]
        public static void BuildAndPublish()
        {
            if (!EditorUtility.DisplayDialog("Team3",
                    "WebGL 版をビルドして GitHub Pages（gh-pages ブランチ）に公開します。\n" +
                    "公開リポジトリなので、誰でも URL から開ける状態になります。続けますか？", "公開する", "キャンセル"))
                return;

            if (!BuildTools.BuildWebGLForPublish()) return;
            Publish();
        }

        [MenuItem("Team3/Build/Publish existing WebGL build (no rebuild)", priority = 201)]
        public static void PublishOnly()
        {
            if (!File.Exists(Path.Combine(ProjectRoot, WebGLDir, "index.html")))
            {
                EditorUtility.DisplayDialog("Team3", "Builds/WebGL がありません。先にビルドしてください。", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Team3", "既存の Builds/WebGL を GitHub Pages に公開します。続けますか？", "公開する", "キャンセル"))
                return;
            Publish();
        }

        private static string ProjectRoot => Path.GetDirectoryName(UnityEngine.Application.dataPath);

        private static void Publish()
        {
            string root = ProjectRoot;
            string worktree = Path.Combine(root, WorktreeDir);
            try
            {
                Progress("worktree を準備中...", 0.1f);
                EnsureWorktree(root, worktree);

                Progress("ビルドをコピー中...", 0.3f);
                ClearExceptGit(worktree);
                CopyDirectory(Path.Combine(root, WebGLDir), worktree);
                File.WriteAllText(Path.Combine(worktree, ".nojekyll"), ""); // _ で始まるファイルを無視させない

                Progress("コミット中...", 0.5f);
                Git(worktree, "add -A");
                string message = $"Publish WebGL build {DateTime.Now:yyyy-MM-dd HH:mm}";
                bool hasHead = TryGit(worktree, "rev-parse --verify HEAD", out _);
                Git(worktree, hasHead ? $"commit --amend --allow-empty -q -m \"{message}\"" : $"commit -q -m \"{message}\"");

                Progress("GitHub へ push 中...（数分かかることがあります）", 0.7f);
                Git(worktree, $"push -f origin {Branch}", timeoutSeconds: 900);

                string url = GuessPagesUrl(root);
                Debug.Log($"[Team3] GitHub Pages へ公開しました: {url}（反映まで 1〜2 分かかります）");
                EditorUtility.DisplayDialog("Team3",
                    $"公開しました。\n{url}\n\n反映まで 1〜2 分かかります。\n" +
                    "初回のみ GitHub のリポジトリの Settings > Pages で\n「Deploy from a branch」「gh-pages」「/ (root)」を選んで Save してください。", "OK");
            }
            catch (Exception e)
            {
                Debug.LogError("[Team3] GitHub Pages への公開に失敗しました: " + e.Message);
                EditorUtility.DisplayDialog("Team3", "公開に失敗しました。\n" + e.Message, "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ---------------------------------------------------------------- git

        private static void EnsureWorktree(string root, string worktree)
        {
            if (File.Exists(Path.Combine(worktree, ".git")) || Directory.Exists(Path.Combine(worktree, ".git")))
                return;

            Git(root, "worktree prune");
            if (Directory.Exists(worktree)) Directory.Delete(worktree, true);

            TryGit(root, $"ls-remote --heads origin {Branch}", out string remote);
            if (!string.IsNullOrWhiteSpace(remote))
            {
                Git(root, $"fetch -q origin {Branch}");
                Git(root, $"worktree add -f -B {Branch} \"{WorktreeDir}\" origin/{Branch}");
                return;
            }

            // gh-pages がまだ無い: 履歴を持たない（orphan）ブランチとして作る
            if (TryGit(root, $"rev-parse --verify refs/heads/{Branch}", out _))
                Git(root, $"branch -D {Branch}");
            Git(root, $"worktree add -f --detach \"{WorktreeDir}\" HEAD");
            Git(worktree, $"checkout -q --orphan {Branch}");
            Git(worktree, "rm -rf -q --ignore-unmatch .");
        }

        private static string GuessPagesUrl(string root)
        {
            // git@github.com:Owner/Repo.git / https://github.com/Owner/Repo.git → https://owner.github.io/Repo/
            if (!TryGit(root, "remote get-url origin", out string remote)) return "(URL 不明)";
            remote = remote.Trim();
            int i = remote.IndexOf("github.com", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return remote;
            string path = remote.Substring(i + "github.com".Length).TrimStart(':', '/');
            if (path.EndsWith(".git")) path = path.Substring(0, path.Length - 4);
            var parts = path.Split('/');
            return parts.Length >= 2 ? $"https://{parts[0].ToLowerInvariant()}.github.io/{parts[1]}/" : remote;
        }

        private static void Git(string workingDir, string args, int timeoutSeconds = 120)
        {
            if (!RunGit(workingDir, args, timeoutSeconds, out string output))
                throw new Exception($"git {args}\n{output}");
        }

        private static bool TryGit(string workingDir, string args, out string output)
        {
            return RunGit(workingDir, args, 120, out output);
        }

        private static bool RunGit(string workingDir, string args, int timeoutSeconds, out string output)
        {
            var psi = new ProcessStartInfo("git", args)
            {
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            // 認証などで入力待ちになって固まらないようにする
            psi.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";

            using (var p = new Process { StartInfo = psi })
            {
                var sb = new StringBuilder();
                p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                try
                {
                    p.Start();
                }
                catch (Exception e)
                {
                    output = "git を実行できませんでした（インストールと PATH を確認してください）: " + e.Message;
                    return false;
                }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutSeconds * 1000))
                {
                    try { p.Kill(); } catch { /* 終了済み */ }
                    output = $"タイムアウトしました（{timeoutSeconds} 秒）";
                    return false;
                }
                p.WaitForExit();
                lock (sb) output = sb.ToString();
                return p.ExitCode == 0;
            }
        }

        // ---------------------------------------------------------------- files

        private static void ClearExceptGit(string dir)
        {
            foreach (var file in Directory.GetFiles(dir))
            {
                if (Path.GetFileName(file) == ".git") continue; // worktree の .git はファイル
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            foreach (var sub in Directory.GetDirectories(dir))
            {
                if (Path.GetFileName(sub) == ".git") continue;
                Directory.Delete(sub, true);
            }
        }

        private static void CopyDirectory(string source, string dest)
        {
            foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(dest, Path.GetRelativePath(source, dir)));
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                File.Copy(file, Path.Combine(dest, Path.GetRelativePath(source, file)), true);
        }

        private static void Progress(string info, float t) => EditorUtility.DisplayProgressBar("GitHub Pages", info, t);
    }
}
