# SonarQube 連携設定ガイド

AutoDiAttributes における SonarQube (`https://sonarqube.home.internal`) の運用・セットアップ手順です。
構成は MediaDeck に合わせていますが、Windows 固有の要素（WinUI 3）がないため、**Linux エージェントで実行**します。

## 構成ファイル一覧

| ファイル | 用途 |
| --- | --- |
| `Jenkinsfile` | Jenkins からビルド・単体テスト・SonarQube 解析を実行するための Declarative Pipeline（Linux / `sh`） |
| `SonarQube.Analysis.xml` | `dotnet-sonarscanner` の共通設定（サーバー URL、除外パス、TRX/OpenCover レポートパス） |
| `.config/dotnet-tools.json` | ローカルツールとして `dotnet-sonarscanner` のバージョンを固定 |
| `.sonarlint/AutoDiAttributes.json` | Visual Studio（SonarQube for IDE）向け共有 Connected Mode 設定 |
| `.sonarlint/connectedMode.json` | VS Code（SonarQube for IDE）向け共有 Connected Mode 設定 |

- プロジェクトキー: `xm-i_AutoDiAttributes`（SonarQube 側でこのキーのプロジェクトを作成する。別のキーにする場合は `Jenkinsfile` と `.sonarlint/*.json` を合わせて変更する）
- 解析対象から除外: 動作確認用サンプル（`samples/**`）、自動生成ファイル（`*.g.cs`）
- カバレッジ計測から除外: 上記に加えてテストプロジェクト（`AutoDiAttributes.Generator.Tests/**`）
- ジェネレーターはテスト内で実行されるため、`AutoDiAttributes.Generator` のカバレッジも計測される

> [!NOTE]
> MediaDeck ではこのリポジトリをサブモジュール（`lib/AutoDiAttributes`）として取り込み、MediaDeck 側の解析からは除外しています。
> このリポジトリに `Directory.Build.targets` を追加すると、MediaDeck の `Directory.Build.targets`（`SonarQubeExclude` の設定）がサブモジュールのプロジェクトに適用されなくなるため、追加しないでください。

---

## 1. Jenkins 側のセットアップ

### エージェントの要件
`Jenkinsfile` は `agent any` で、Linux ノード（Jenkins コントローラの組み込みノードなど）で実行します。MediaDeck 用の Windows エージェントは「ラベルが一致するジョブのみ」の設定のため、こちらのジョブは割り当てられません。

- **.NET SDK Support** プラグインで、.NET 10 SDK のツールを名前 `.NET10` で登録する（**Manage Jenkins > Tools > .NET SDK installations**）。`Jenkinsfile` は `withDotNet(sdk: '.NET10')` でこのツールを PATH に追加する
  - .NET 10 SDK では net11.0 をビルドできないため、Jenkins では `-p:TestTargetFrameworks=net10.0` を付けて net10.0 だけでテストする（net11.0 のテストは GitHub Actions で実行している）
  - 名前を変える場合は `Jenkinsfile` の `withDotNet(sdk: '.NET10')` を合わせて変更する
- **Git**
- **Java は不要**です。`dotnet-sonarscanner` 12 系は、スキャナー用の JRE を SonarQube サーバーから自動で取得します。

### SonarQube 連携設定（プラグインを使う場合・推奨）
MediaDeck で設定済みの内容をそのまま使えます。

1. **SonarQube Scanner** プラグインと、**Manage Jenkins > System > SonarQube servers** の `SonarQube`（`Jenkinsfile` の `withSonarQubeEnv('SonarQube')` と一致）
2. SonarQube 側で、プロジェクトキー `xm-i_AutoDiAttributes` のプロジェクトを作成する
3. トークン: MediaDeck 用に**プロジェクトトークン**を登録している場合、そのトークンではこのプロジェクトを解析できません。**グローバル解析トークン**またはユーザートークンをサーバー設定に登録するか、プロジェクトごとのトークンを下記「プラグインを使わない場合」の方法で渡してください
4. Pipeline ジョブで本リポジトリの `Jenkinsfile` を指定する（**Branches to build**: `*/master`）

> **Quality Gate によるビルド成否判定**:
> `dotnet-sonarscanner begin` に `/d:sonar.qualitygate.wait=true`（タイムアウト 300 秒）を指定しており、`end` 実行時に Quality Gate の評価完了を待機して、Failed の場合はビルドを失敗させます（Webhook 設定は不要）。

### プラグインを使わず Credentials のみで実行する場合
`Jenkinsfile` 内の `withSonarQubeEnv('SonarQube') { ... }` を、コメントにある `withCredentials([string(credentialsId: 'sonarqube-token', variable: 'SONAR_AUTH_TOKEN')]) { ... }` に差し替えてください。

### 内部 HTTPS 証明書（`PKIX path building failed` 対策）
`https://sonarqube.home.internal` が内部 CA の証明書を使っている場合、スキャナーの Java が証明書を信頼できず `end` ステップで SSL エラーになることがあります。

- **方法 1**: エージェントの Java 用トラストストア（例: Ubuntu の `ca-certificates-java` が管理する `/etc/ssl/certs/java/cacerts`）にルート CA を追加し、`Jenkinsfile` の `environment` にある `SONAR_SCANNER_OPTS` 行を有効化する
- **方法 2**: PKCS#12 形式のトラストストア（`.p12`）を用意し、`dotnet-sonarscanner begin` に `/d:sonar.scanner.truststorePath=...` と `/d:sonar.scanner.truststorePassword=...` を追加する

### GitHub Webhook と Slack 通知
MediaDeck と同じ設定です（MediaDeck の `docs/sonarqube.md` を参照）。

- GitHub の **Settings > Webhooks** に `https://<Jenkinsの公開URL>/github-webhook/` を `push` イベントで登録し、初回のみ手動でビルドする
- ビルド失敗時は Slack（チャンネル ID: `G016QPXM4DR`）に通知する。チャンネルを変える場合は `Jenkinsfile` の `slackSend(...)` の `channel` を変更する

---

## 2. IDE（Visual Studio / VS Code）での Connected Mode 設定

トークンなどの秘密情報はリポジトリに含めていないため、初回のみ各 IDE で自分の SonarQube トークンを登録してください。

- **Visual Studio**: 拡張機能 **SonarQube for Visual Studio** をインストールし、`AutoDiAttributes.slnx` を開いて表示される共有バインドの案内に従う（`.sonarlint/AutoDiAttributes.json` が自動検出される）
- **VS Code**: **SonarQube for IDE**（`sonarsource.sonarlint-vscode`）をインストールし、`.sonarlint/connectedMode.json` を検出した通知で **Use Configuration** を選ぶ

---

## 3. ローカルからの手動スキャン実行例（動作確認用）

```bash
export SONAR_TOKEN="<あなたのSonarQubeトークン>"

dotnet tool restore
dotnet restore AutoDiAttributes.slnx

# .NET 11 SDK がない場合は、restore / build / test に -p:TestTargetFrameworks=net10.0 を付ける

dotnet tool run dotnet-sonarscanner begin \
  /k:"xm-i_AutoDiAttributes" \
  /n:"AutoDiAttributes" \
  /s:"$(pwd)/SonarQube.Analysis.xml" \
  /d:sonar.token="$SONAR_TOKEN"

dotnet build AutoDiAttributes.slnx -c Release --no-restore

dotnet test AutoDiAttributes.Generator.Tests/AutoDiAttributes.Generator.Tests.csproj \
  -c Release \
  --no-build \
  --logger trx \
  --collect "XPlat Code Coverage;Format=opencover" \
  --results-directory ./TestResults

dotnet tool run dotnet-sonarscanner end /d:sonar.token="$SONAR_TOKEN"
```
