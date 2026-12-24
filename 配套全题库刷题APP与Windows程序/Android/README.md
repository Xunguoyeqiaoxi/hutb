# HUTB期末复习 · Android

纯离线刷题客户端，不属于学校官方应用。统一题库包含 8,588 道题、32 门课程，包含单选、多选、判断、填空、简答、计算、证明等真实题型。进度、错题和收藏均保存在设备本地。原资料答案、非官方参考、AI参考答案和待核答案明确区分，AI及待核不自动判分；模拟测验使用可自动判分的客观题。

## 构建环境

- Python 3（构建准备器仅用标准库）、JDK 17 或更新版本（已用 JDK 23 实际构建）。
- Android SDK 平台 36，Build Tools 36.0.0（AAPT2、D8、zipalign、apksigner）。
- Android API 23+，target SDK 36。不依赖 Gradle/npm 下载、广告或登录账户。
- 可选回归依赖：Node.js；截图复现需单独安装 Playwright 和独立 Chromium headless shell（不使用日常浏览器配置）。

## 数据与可复现构建

从本项目 Release 获取 `question_bank.json.gz`，保存为 `data/question_bank.json.gz`。数据生成器也接受解压后的 JSON，并严格检查解压后原 JSON 的 SHA-256：

`38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6`

在 PowerShell 从本目录执行：

    .\prepare-unified.ps1 -Manifest .\data\question_bank.json.gz -ExpectedSha256 38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6 -ExpectedQuestions 8588 -ExpectedPapers 129 -AssetDir .\final-assets
    .\android\build.ps1 -AssetDir .\final-assets -OutputApk .\release\HUTB_Study_Android.apk -Sdk $env:ANDROID_HOME -Jdk $env:JAVA_HOME

`ExpectedPapers` 指内部溯源记录数，并不是额外资料功能。生成器在全新资产目录写入题库，按真实 PNG 字节 SHA-256 去重；841 处引用变为 431 张图片、题库脚本 10,834,570 字节。题图按当前题目延迟加载。本机题库、构建产物及签名密钥不纳入源代码。若系统盘空间不足，可通过 `-AssetDir`、`-BuildDir`、`-OutputApk` 指定有余量的独立磁盘目录。

发行 APK 使用包名 `org.hutbstudy.papers.local`，显示名 HUTB期末复习，versionName 1.1.1 / versionCode 3，兼容已有发行版签名和本地进度键。自行首次构建会生成本机签名，功能代码可复现，但不能覆盖不同签名的发行 APK。发行签名私钥不随源代码提供。

## 验收

解压原冻结数据的 SHA、8,588 道题的唯一 ID、32 门实际有题课程、431 张去重净 PNG、题型筛选、AI/待核不自动判分、真实进度保存及无网络入口，实际前端全量回归 10/10 通过。SDK/JDK 编译、APK v1/v2/v3 签名、ZIP 完整性、定制墨绿书页 launcher 图标与应用资源哈希核对均通过。发行 APK SHA-256：

`00498c54c76b3c3e6dae6587b10d5e457003a84ef3c037bc3a6503c4f4c6932b`

    python .\prepare-unified.py --self-test
    node .\tests\direct-ui-fixture.cjs
    node .\tests\verify-offline.cjs .\final-assets .\data\question_bank.json.gz 38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6

展示图为本版实际 HTML/JS 的隔离无头手机视窗渲染，非 Android 真机截图。Android 真机安装和手感仍需验证。题库/许可参见 LICENSE_CHECK.md。
