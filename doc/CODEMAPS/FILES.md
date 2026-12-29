# AutoDock — File Map

**Đối chiếu:** 2026-12-29. Danh sách dưới đây bám cây hiện hành, không cố định số dòng vì source thay đổi thường xuyên. Output `bin/`, `obj/`, `.vs/` và `.git/` không phải source.

```text
src/AutoDock/
├─ AutoDock.csproj
├─ AGENTS.md
├─ DesktopUI/
│  ├─ Program.cs
│  ├─ MainForm.cs
│  ├─ MainForm.{ActivityLog,ActivityPanel,BackgroundMode,DeviceListActions,
│  │              DeviceListView,DeviceRuntime,Layout,WindowChrome}.cs
│  ├─ Controls/
│  │  ├─ ActivityConfigurationPanel.cs
│  │  ├─ ActivityListView.cs
│  │  ├─ ActivityLogView.cs
│  │  ├─ DarkMenu.cs
│  │  ├─ DeviceListView.cs
│  │  ├─ DoubleBufferedPanel.cs
│  │  ├─ MouseWheelFilter.cs
│  │  ├─ TabButtonControl.cs
│  │  ├─ TitleBarControl.cs
│  │  └─ TrayIconHost.cs
│  ├─ Models/{ActivityItem,DeviceRow,GameRecoveryState}.cs
│  └─ Theme/DarkPalette.cs
├─ DeviceResearch/
│  ├─ Models/{DeviceResearchDocument,DeviceResearchRecord}.cs
│  ├─ Persistence/DeviceResearchStore.cs
│  └─ Services/{DeviceResearchObservation,DeviceResearchService}.cs
├─ EmulatorControl/
│  ├─ Models/EmulatorCommandResult.cs
│  └─ Services/
│     ├─ BlueStacksInstanceService.cs
│     ├─ EmulatorProviderClassifier.cs
│     ├─ EmulatorStartupModels.cs
│     ├─ EmulatorStartupQueue.cs
│     └─ LdPlayerInstanceService.cs
├─ GameConnection/
│  ├─ Models/GameState.cs
│  ├─ Resources/
│  │  ├─ AccountConflictMessage.png
│  │  ├─ AccountConflictRestartButton.png
│  │  ├─ CocosGameThreadInvoke.java
│  │  ├─ EventBannerCta.png
│  │  ├─ EventBannerNoShowLabel.png
│  │  └─ EventPageBackButton.png
│  └─ Services/
│     ├─ AdbCommandRunner.cs
│     ├─ AdbDeviceService.cs
│     ├─ AdbExecutableLocator.cs
│     ├─ CocosTaskPanelOpener.cs
│     ├─ DeviceOperationCoordinator.cs
│     ├─ GameAccountConflictService.cs
│     ├─ GameEventBannerService.cs
│     ├─ GameLaunchService.cs
│     ├─ GameRuntimeMonitor.cs
│     └─ IGameStateReader.cs
└─ DailyQuest/
   ├─ DesktopUI/DailyQuestConfigurationPanel.cs
   ├─ Models/
   │  ├─ DailyQuestCatalog.cs
   │  ├─ DailyQuestFlowCatalog.cs
   │  ├─ DailyQuestProtocolContract.cs
   │  ├─ DailyTaskProtocolMessages.cs
   │  └─ QuestState.cs
   └─ Services/
      ├─ DailyQuestExecutionQueue.cs
      ├─ DailyQuestPresenceTracker.cs
      ├─ DailyTaskProtocolCodec.cs
      ├─ HeroRecruitmentPlanner.cs
      ├─ LoginQuestPlanner.cs
      └─ QuestStateMachine.cs

tests/AutoDock.Tests/
├─ AutoDock.Tests.csproj
├─ Program.cs
├─ TestData.cs
├─ BlueStacksInstanceServiceTests.cs
├─ CocosTaskPanelOpenerTests.cs
├─ DeviceOperationCoordinatorTests.cs
├─ EmulatorDiscoveryTests.cs
├─ EmulatorStartupQueueTests.cs
├─ GameStateReaderTests.cs
├─ DailyTaskProtocolCodecTests.cs
├─ HeroRecruitmentPlannerTests.cs
├─ LoginQuestPlannerTests.cs
├─ QuestStateMachineTests.cs
└─ Fixtures/
   ├─ MockGameState.json
   ├─ NhiemVuNgay-2026-12-24.json
   └─ OpenCode-Envelope.json
```

## Điểm vào theo nhiệm vụ

| Tác vụ | File/call path chính |
|---|---|
| Khởi động/khung UI | `DesktopUI/Program.cs`, `MainForm.cs`, `MainForm.Layout.cs` |
| Danh sách giả lập và lưu hồ sơ | `DeviceResearchService`, `DeviceResearchStore`, `MainForm.DeviceListActions.cs` |
| ADB discovery và BlueStacks auto-connect | `AdbDeviceService`, `BlueStacksInstanceService`, `MainForm.DeviceRuntime.cs` |
| Runtime/recovery | `GameRuntimeMonitor`, `GameLaunchService`, `MainForm.DeviceRuntime.cs` |
| Daily login task 1001 | `MainForm.DeviceRuntime.cs` → `MainForm.ActivityPanel.cs` → `CocosTaskPanelOpener.cs` → `Resources/CocosGameThreadInvoke.java` |
| Cấu hình quest offline | `DailyQuestConfigurationPanel`, `DailyQuestCatalog`, `MainForm.ActivityPanel.cs` |
| Kiểm tra queue theo thiết bị | `DeviceOperationCoordinator.cs` |

`ActivityConfigurationPanel.cs` và `DesktopUI/Models/GameRecoveryState.cs` còn trong cây nhưng hiện không phải implementation được MainForm dùng: cấu hình được dựng trong `MainForm.ActivityPanel.cs`, recovery state đang là lớp lồng trong `MainForm.DeviceRuntime.cs`.
