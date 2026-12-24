# HUTB期末复习 Windows

非学校官方的离线学习交流工具。选择科目、客观题/主观题、具体题型或试卷，顺序/随机练习；模拟测验只采用有原资料答案且允许自动判分的客观题。原资料答案不代表校方认证；AI参考答案需自行复查，缺失答案不自动判分。收藏、错题与学习记录保存在本机，不发送到网络。本应用不内置原卷文件、不打开外部资料链接，题目出处只作为纯文本显示。

## Windows 安装
下载 HutbStudy-Setup-1.0.0.exe，双击按提示完成安装；Windows x64，无需管理员权限或另装 .NET。也可直接运行 HutbStudyPublic.exe 便携程序。程序本身未做商业代码签名，首次运行时依据系统提示确认来源及发布文件 SHA-256。首次启动仅在未有新版记录时尝试读取旧完整学习记录，不修改原应用数据。

## 源码构建
需要 Windows x64、.NET 10 SDK、Python 3.10+、Inno Setup 6.5+。本次验证环境为 .NET SDK 10.0.400 / Inno Setup 6.7.1。冻结数据 8588 道题、129 个出处；原始 JSON SHA-256: 38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6。Release 提供离线题库压缩数据（gzip 的 SHA-256 与展开 JSON 不同）；prepare_unified.py 会验证展开后的 SHA 以及批准图片哈希。approved_image_hashes.json 为清洁PNG白名单。运行：

``powershell
python .\prepare_unified.py .\question_bank.json.gz ..\release-simplified-final\payload --expected-sha 38de15e4caa001643d9dee0aef36b02aab2c893d4bafcedd9a8d95ee9ebf44d6 --expected-questions 8588 --expected-papers 129 --image-allowlist .\approved_image_hashes.json
$payload=(Resolve-Path ..\release-simplified-final\payload).Path
dotnet publish .\HutbStudy.csproj -c Release -r win-x64 --self-contained true "-p:BanksResource=$payload\banks.json.gz" "-p:PapersResource=$payload\papers.json.gz" "-p:ImagesResource=$payload\images.zip" -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o ..\release-simplified-final\publish
New-Item -ItemType Directory -Force ..\release-simplified-final\notices | Out-Null
Copy-Item .\notices\* ..\release-simplified-final\notices -Recurse -Force
& 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' .\setup_unified.iss
``

许可证及第三方通知见 notices。原卷/资料题目文字版权不等同于本应用源码许可。
