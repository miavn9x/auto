using AutoDock.GameConnection.Services;

namespace AutoDock.Tests;

internal static class CocosTaskPanelOpenerTests
{
    [TestCase("CL01")]
    public static void CL01_BuildClaimJavascriptCoversTask1001OneShotClaimFlow()
    {
        const string marker = "AUTODOCK_DAILY_RESULT:abc123:";
        var javascript = CocosTaskPanelOpener.BuildClaimJavascript(marker);

        Check.True(javascript.Contains("chunks:///_virtual/UIManager.ts", StringComparison.Ordinal), "uses Cocos UIManager module");
        Check.True(javascript.Contains("manager.show(taskViewType, 1)", StringComparison.Ordinal), "opens TaskView");
        Check.True(javascript.Contains("view._onBtnDailyTask()", StringComparison.Ordinal), "selects daily tab");
        Check.True(javascript.Contains("candidate.name === \"1001\"", StringComparison.Ordinal), "finds rendered task 1001 row by name");
        Check.True(javascript.Contains("Number(candidate.itemData.id) === 1001", StringComparison.Ordinal), "finds rendered task 1001 row by id");
        Check.True(javascript.Contains("stateIndex !== 1", StringComparison.Ordinal), "requires claim-ready state index 1");
        Check.True(javascript.Contains("comp._taskResp.dailyTask", StringComparison.Ordinal), "reads task model from response snapshot");
        Check.True(javascript.Contains("comp._dailyTasks", StringComparison.Ordinal), "falls back to daily task model list");
        Check.True(javascript.Contains("alreadyClaimed", StringComparison.Ordinal), "detects already claimed task state");
        Check.True(javascript.Contains("progressComplete", StringComparison.Ordinal), "distinguishes completed progress from claimed reward");
        Check.True(javascript.Contains("row._onBtnOperate();", StringComparison.Ordinal), "invokes operate handler");
        Check.Equal(1, Count(javascript, "row._onBtnOperate()"), "invokes operate handler exactly once");
        Check.True(javascript.Contains("responseDeadline = Date.now() + 30000", StringComparison.Ordinal), "waits bounded 30 seconds for callback or model update");
        Check.True(javascript.Contains("rewardClaimed", StringComparison.Ordinal), "observes client reward callback and model flag");
        Check.True(javascript.Contains("serverReadback: \"not independently verified\"", StringComparison.Ordinal), "does not claim server readback");
        Check.Equal(0, Count(javascript, "__MARKER__"), "all marker placeholders replaced");
        Check.Equal(0, Count(javascript, "__CLAIM_TASK_EXPRESSION__"), "claim expression placeholder replaced");
        Check.True(javascript.Contains(marker, StringComparison.Ordinal), "uses caller marker");
    }

    [TestCase("CL02")]
    public static void CL02_FindLatestMarkerPayloadUsesLastMatchingLogLine()
    {
        const string marker = "AUTODOCK_DAILY_RESULT:run1:";
        const string logcat =
            "D/Cocos: old " + marker + "{\"dailyAvailable\":false}\r\n" +
            "D/Cocos: unrelated\r\n" +
            "D/Cocos: new " + marker + "{\"dailyAvailable\":true,\"selectedIndex\":1} \r\n";

        var payload = CocosTaskPanelOpener.FindLatestMarkerPayload(logcat, marker);

        Check.Equal("{\"dailyAvailable\":true,\"selectedIndex\":1}", payload, "last marker line is extracted and trimmed");
    }

    [TestCase("CL03")]
    public static void CL03_ParseAndValidateSuccessfulClaimMarkerStillMarksServerReadbackUnverified()
    {
        const string json =
            "{\"dailyAvailable\":true,\"selectedIndex\":1,\"taskId\":1001,\"taskRowFound\":true," +
            "\"stateIndex\":1,\"claimInvoked\":true,\"responseCallbackObserved\":true," +
            "\"alreadyClaimed\":false,\"rewardClaimedObserved\":true,\"progressComplete\":true," +
            "\"serverReadback\":\"not independently verified\"}";

        var marker = CocosTaskPanelOpener.ParseClaimMarker(json);
        var message = CocosTaskPanelOpener.ValidateClaimMarker(marker, "emulator-5554");

        Check.True(marker.DailyAvailable, "daily tab available");
        Check.Equal(1, marker.SelectedIndex, "daily tab selected");
        Check.True(marker.TaskRowFound, "task row found");
        Check.Equal<int?>(1, marker.StateIndex, "claim-ready state");
        Check.True(marker.ClaimInvoked, "handler invoked");
        Check.True(marker.ResponseCallbackObserved, "client callback observed");
        Check.True(marker.RewardClaimedObserved, "rewardClaimed=true observed after claim");
        Check.Equal<bool?>(true, marker.ProgressComplete, "progress complete recorded separately from claimed flag");
        Check.True(message.Contains("emulator-5554", StringComparison.Ordinal), "message names serial");
        Check.True(message.Contains("Nhiệm vụ Đăng nhập", StringComparison.Ordinal), "message uses the daily task name");
        Check.True(message.Contains("game đã báo đã nhận thưởng", StringComparison.Ordinal), "message reports observed game confirmation");
        Check.True(message.Contains("chưa kiểm tra lại từ máy chủ", StringComparison.Ordinal), "message avoids claiming server confirmation");
        Check.True(!message.Contains("rewardClaimed", StringComparison.Ordinal) &&
                   !message.Contains("handler", StringComparison.Ordinal) &&
                   !message.Contains("1001", StringComparison.Ordinal),
            "message avoids internal field names and task id");
    }

    [TestCase("CL04")]
    public static void CL04_ValidateMarkerTreatsMissingResponseCallbackAsUnknown()
    {
        var marker = new CocosTaskClaimMarker(
            true, 1, true, 1, true, ResponseCallbackObserved: false,
            AlreadyClaimed: false, RewardClaimedObserved: false, ProgressComplete: true, null);

        var exception = Check.Throws<InvalidOperationException>(
            () => CocosTaskPanelOpener.ValidateClaimMarker(marker, "emulator-5554"),
            "missing callback must fail as unknown");

        Check.True(exception.Message.Contains("Chưa xác định", StringComparison.Ordinal), "unknown status is reported in Vietnamese");
        Check.True(exception.Message.Contains("Không tự động thử lại", StringComparison.Ordinal), "does not retry");
        Check.True(!exception.Message.Contains("rewardClaimed", StringComparison.Ordinal) &&
                   !exception.Message.Contains("handler", StringComparison.Ordinal),
            "error avoids internal field names");
    }

    [TestCase("CL05")]
    public static void CL05_ValidateMarkerSkipsIncompleteTaskAndRejectsMissingRow()
    {
        var notReady = new CocosTaskClaimMarker(
            true, 1, true, 0, ClaimInvoked: false, ResponseCallbackObserved: false,
            AlreadyClaimed: false, RewardClaimedObserved: false, ProgressComplete: false, null);
        var notReadyMessage = CocosTaskPanelOpener.ValidateClaimMarker(notReady, "emulator-5554");
        Check.True(notReadyMessage.Contains("Nhiệm vụ Đăng nhập chưa hoàn thành", StringComparison.Ordinal), "incomplete task is skipped");
        Check.True(notReadyMessage.Contains("bỏ qua", StringComparison.Ordinal), "incomplete task skip is explicit");
        Check.True(!notReadyMessage.Contains("handler", StringComparison.Ordinal), "skip message avoids internal handler term");
        Check.True(!notReady.ClaimInvoked, "state 0 must not invoke claim");

        var missingRow = new CocosTaskClaimMarker(
            true, 1, TaskRowFound: false, null, ClaimInvoked: false, ResponseCallbackObserved: false,
            AlreadyClaimed: false, RewardClaimedObserved: false, ProgressComplete: null,
            "Task 1001 rendered row was not found by ID");
        var missingRowError = Check.Throws<InvalidOperationException>(
            () => CocosTaskPanelOpener.ValidateClaimMarker(missingRow, "emulator-5554"),
            "missing row fails validation");
        Check.True(missingRowError.Message.Contains("Không tìm thấy Nhiệm vụ Đăng nhập", StringComparison.Ordinal), "task name is reported");
        Check.True(!missingRowError.Message.Contains("1001", StringComparison.Ordinal) &&
                   !missingRowError.Message.Contains("row", StringComparison.Ordinal),
            "missing row error avoids internal task id and row term");
    }

    [TestCase("CL06")]
    public static void CL06_ValidateMarkerSkipsAlreadyClaimedTaskEvenWhenRowIsHidden()
    {
        const string json =
            "{\"dailyAvailable\":true,\"selectedIndex\":1,\"taskId\":1001,\"taskRowFound\":false," +
            "\"stateIndex\":-1,\"claimInvoked\":false,\"responseCallbackObserved\":true," +
            "\"alreadyClaimed\":true,\"rewardClaimedObserved\":true,\"progressComplete\":true,\"error\":null}";

        var marker = CocosTaskPanelOpener.ParseClaimMarker(json);
        var message = CocosTaskPanelOpener.ValidateClaimMarker(marker, "emulator-5554");

        Check.True(marker.AlreadyClaimed, "already claimed flag is parsed");
        Check.True(!marker.ClaimInvoked, "already claimed task does not invoke handler again");
        Check.True(message.Contains("Nhiệm vụ Đăng nhập đã được nhận thưởng trước đó", StringComparison.Ordinal), "skip reason is explicit");
        Check.True(message.Contains("bỏ qua", StringComparison.Ordinal), "already claimed task is skipped");
        Check.True(!message.Contains("rewardClaimed", StringComparison.Ordinal) &&
                   !message.Contains("1001", StringComparison.Ordinal),
            "already-claimed message avoids internal field names and task id");
    }

    private static int Count(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
