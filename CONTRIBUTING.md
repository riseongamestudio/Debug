# Đóng góp Debug

Tác giả/reviewer đọc [luật RiseOn](https://github.com/riseongamestudio/upm/blob/15ee0399411f43fb75429b772ec76787bd4f20fe/CONTRIBUTING.md). C# dùng BOM/CRLF, không newline cuối; comments American English, const PascalCase, fields lowerCamelCase, public tối thiểu. Mọi asmdef gate Odin trừ Requirements. Không shim/fallback-success, không sửa SDK/game ngoài thao tác explicit.

## Generator

Người sửa dùng .NET SDK 8.0.408:

```powershell
./tools/build-generator.ps1
./tools/build-generator.ps1 -Check
dotnet restore Generator~/Tests/GeneratorChecks.csproj --locked-mode
dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release --no-restore
```

Commit source, lockfiles, DLL có label RoslynAnalyzer và .meta. Người dùng pack không cần SDK. Giữ compilation của contract riêng, private helpers từng owner assembly và hook AfterAssembliesLoaded sau reset SubsystemRegistration; host dùng BeforeSceneLoad.

DebugWidgets, DebugInput, DebugCatalog.RegisterGenerated và DebugPreference.BindGenerated có public access vì helper sinh trong assembly của owner gọi chúng. Consumer viết attributes/SDK, không gọi registry/widget helpers thủ công. Các descriptors/layout/host/collectors/settings còn lại là internal. DebugFlagActivator là component kế thừa được; dữ liệu/kết quả/attribute có thể sealed.

## Kiểm

Người kiểm tạo bản chép theo PackageTemplate/tools, có timeout, ngoài repo. Dependency local cũng phải chép. Không Unity GUI; không đưa license/secret vào package hoặc evidence. Thêm testables com.riseon.debug vào manifest bản chép. Chạy -runTests -testPlatform EditMode rồi PlayMode với -testResults; bỏ -quit để Test Framework tự thoát, xác nhận XML có số test thực.

Người kiểm fixture dùng -executeMethod RiseOn.Debug.Tests.DebugAcceptance.Setup -debugAcceptance trong bản chép trống; nó tạo settings/scene và chọn IL2CPP ARM64 Android. Chờ compile invocation tiếp theo. CompileMatrix kiểm một loại theo -riseonBuildType mỗi invocation với -buildTarget Android để tránh Unity đổi target/compile lại DLL đang load trong một process. BuildAndroid build APK bằng adapter; -debugClean thêm CleanBuildCache. Evidence nằm cạnh project trong thư mục evidence. Không scan payload Final.

Người kiểm lifecycle chạy -executeMethod RiseOn.Debug.Tests.DebugLifecycleAcceptance.Run, không -quit; entry tự thoát sau hai lần Play tắt domain/scene reload. Mọi process vẫn có watchdog. Người kiểm chuyển Play selection bằng SelectTester/SelectMarketing/SelectFinal rồi chạy PlayMode ở invocation tiếp theo. Unity batchmode không thay kiểm touch/multitouch/keyboard/notch/nhiệt trên Android/iOS thật.

Người kiểm lint dùng python tools/riseon.py check --root . --all --worktree --json-output <ngoài-repo>. Chép các .meta Unity sinh từ đúng package copy về source, giữ GUID và bỏ meta của tooling được export-ignore. Trước release chạy generator parity/lint raw HEAD/dependencies online và CI, rồi nhận quyền push/tag riêng.

## Sorting order

0–9999 UI game; 10000–19999 màn che Scene; 20000–29999 Debug Unity (mặc định 25000); 30000–32767 native/OS giả lập Editor. Debug chỉ kiểm dải của mình.

Người bảo trì dùng `DebugApply` trong Runtime làm nguồn duy nhất cho nhãn thao tác. Generator checks dùng Roslyn để đọc literal, cả nhánh chưa compile; Markdig 0.37.0 (chỉ dependency của tests) đọc CommonMark trong mọi README và CHANGELOG [Unreleased]. Dev chạy `dotnet restore Generator~/Tests/GeneratorChecks.csproj --locked-mode` rồi `dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release --no-restore` bằng SDK 8.0.408; không sửa lịch sử đã phát hành để làm check xanh.

Người bảo trì fetch đầy đủ lịch sử và tag (`git fetch --tags` nếu clone đã có đủ lịch sử). Generator checks đối chiếu từng mục version với tag phát hành `v<SemVer>` mới nhất có trong lịch sử HEAD, giữ nguyên từng byte sau checkout filter của Git; thêm mục version mới khi phát hành không cần cập nhật check. Repo chưa có tag phát hành sẽ in thông báo bỏ qua; CI checkout dùng `fetch-depth: 0`. Người bảo trì giữ các ca kiểm âm cho literal, constant qua nhiều file, nhánh chưa compile và cấu trúc CommonMark.
