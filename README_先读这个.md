# 怎么用

1. 把这个压缩包里的东西**全部解压到 Unity 工程根目录** `C:\Users\61608\slgtext1.2\`（和 `Assets` 文件夹放在同一层）。
   - Unity 只读取 `Assets` 里面的东西，所以 `docs/`、`raw/`、`CLAUDE.md` 放在工程根目录不会影响游戏。
   - 如果根目录里已经有旧的 `CLAUDE.md`，先备份或者删掉旧的。新版已经把旧版的协作规则合并进来了，旧版原文保存在 `docs/_原始设定文档/zh/旧版_CLAUDE_2026-06.md`。
2. 在这个文件夹里启动 Claude Code。每次新会话都会自动读取 `CLAUDE.md`。
3. 建议第一句话这样说：
   > 读一下 CLAUDE.md 和 docs，再对照 Assets/Scripts 的实际代码，告诉我 docs/脚本索引.md 和现状有什么出入，然后更新它。
4. 用 git 提交一次：`git add CLAUDE.md decisions.md docs` 然后 `git commit -m "add project docs"`。
   - `raw/` 是原始对话记录（约 2MB）。要不要提交都可以；不想提交的话，把 `raw/` 加进 `.gitignore`。

## 以后的习惯
- 有新决定 → 让 Claude Code 追加到 `decisions.md`。
- 某个系统的设定变了 → 更新 `docs/` 里对应的那一篇。
- `CLAUDE.md` 尽量控制在两屏以内，细节放在 docs 里。

## 文件说明
- `docs/00〜07`：从全部对话里整理出来的**现行**设定（矛盾的地方以较新的决定为准）。
- `docs/_原始设定文档/`：6 月写的各篇设定原文（中文 / 日语）。有些内容已经过时，仅供参考。
- `raw/transcripts/`：9 个毕设相关对话的整理版记录（只保留了你和 Claude 的文字，删掉了工具调用）。
- `raw/生成器脚本/`：生成报告、PPT、企划书、宣传视频等的脚本。

## 没有包含的内容
- 你上传过的原始文件、Claude 生成的 docx/pptx/pdf/视频成品（官方导出不包含这些）。
- 代码：在 Chat 里写的代码已经直接写进了 `slgtext1.2`，工程里的文件就是最新版。
- 别的项目：「卒業研究経過（自身と循環 / めぐり・ロカモニ）」「ポートフォリオ作成」、求职 ES 等，都和这个游戏无关，所以没有放进来。
