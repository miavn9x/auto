# Khảo sát kênh tích hợp công khai · OpenCode · 2026-12-26

- **Mã việc:** `AD-GDATA-OPENCODE-20261226-01`
- **Người thực hiện:** OpenCode
- **Phạm vi:** kiểm tra bề mặt tích hợp công khai/được hỗ trợ của game *Thế giới nước sinh tồn* (`com.thegioinuoc.vn` 1.2.4) để đọc quest state hoặc gửi semantic action cho AutoDock. Không sửa source app, không chạy build/test, không chạy lại lệnh ADB đã có, không truy cập `/data`, không hook/RAM/OCR/ảnh/UI-tree/payload mạng và không gửi hành động vào game.

## 1. Kết luận ngắn

**Không tìm thấy public contract (API/SDK/intent/IPC/provider) nào cho phép AutoDock đọc trạng thái nhiệm vụ hoặc gửi hành động ngữ nghĩa của game.** Các thành phần `exported=true` trong manifest chỉ phục vụ launcher, đăng nhập/attribution, thanh toán, Facebook/Firebase/GMS và profile installer. Các provider chứa hoặc phục vụ dữ liệu nội bộ của app đều `exported=false`.

Vì vậy, theo `doc/AutoDock-HienTai/02-KienTruc.md` và Gate 0 trong `03-KeHoach.md`, kết luận giữ nguyên: **`Unsupported`**. Không suy ra capability từ các route Cocos nội bộ (`JumpProxy`, `DailyTaskInfoRequest/Response`, `DrawDailyTaskRewardRequest`) khi chưa có transport công khai được xác minh.

## 2. Nguồn và phương pháp

### Bằng chứng tĩnh (chạy trong lượt này)

- File tĩnh đã có sẵn: `C:\Users\Mia_9x\AppData\Local\Temp\opencode\game_recon\base.apk` (APK base của `com.thegioinuoc.vn` 1.2.4, 11.923.180 byte, SHA-256 `6D4B4E5B42465CE2C428A25730D3B45F915200FB10DDC7AD5CF833ECA5F889CB`).
- Giải mã `AndroidManifest.xml` nhị phân trong `base.apk` bằng trình đọc AXML cục bộ, xuất manifest văn bản 686 dòng tại `C:\Users\Mia_9x\AppData\Local\Temp\opencode\axml_dump\AndroidManifest.xml`; đọc trực tiếp các thẻ `<manifest>`, `<uses-sdk>`, `<application>`, `<activity>`, `<service>`, `<receiver>`, `<provider>`, `<intent-filter>`, `<permission>`.
- Đối chiếu hằng số và contract hiện hành:
  - `src/AutoDock/DailyQuest/Models/DailyQuestProtocolContract.cs`
  - `src/AutoDock/DailyQuest/Models/DailyQuestFlowCatalog.cs`
  - `src/AutoDock/GameConnection/Services/IGameStateReader.cs`
  - `doc/AutoDock-HienTai/NhiemVuNgay-FlowMap.md`
  - `doc/AutoDock-HienTai/02-KienTruc.md`
  - `doc/AutoDock-HienTai/03-KeHoach.md`

### Bằng chứng ADB đã ghi trước đó (chỉ tham chiếu, không chạy lại)

- `doc/Agent-Handoff.md` Lượt 58: thiết bị Android 9/API 28 x86_64; `com.thegioinuoc.vn` `versionName=1.2.4`, `versionCode=14`, `pkgFlags` không có `DEBUGGABLE`; `mResumedActivity`/`mCurrentFocus` là `com.cocos.game.AppActivity`.
- `doc/Agent-Handoff.md` Lượt 59 và `doc/AutoDock-HienTai/02-KienTruc.md`: shell là `uid=2000(shell)`; `/data/user/0/com.thegioinuoc.vn` bị `Permission denied`; `run-as` lỗi `setegid(AID_PACKAGE_INFO) failed: Operation not permitted`; resolver table của `dumpsys package` chỉ có launcher, deep link SDK, provider framework và receiver/service SDK. Lượt này không chạy thêm lệnh ADB nào và không truy cập `/data`.

### Manifest tĩnh đã xác minh

- `<manifest package="com.thegioinuoc.vn">`, `versionCode=14`, `versionName="1.2.4"`, `compileSdkVersion=36`.
- `<uses-sdk android:minSdkVersion=24 android:targetSdkVersion=36>`.
- `<application>`: `android:name="com.pairip.application.Application"`, `isGame=true`, `allowBackup=false`, `largeHeap=true`, `extractNativeLibs=false`, `preserveLegacyExternalStorage=true`, `usesCleartextTraffic=true`, có `networkSecurityConfig` resource ref; **không khai báo `android:debuggable`** (mặc định false, khớp `pkgFlags` không có `DEBUGGABLE` quan sát trước đó).
- Không có `<uses-permission>` nào liên quan đến đọc/ghi dữ liệu nhiệm vụ của app khác; permission tự định nghĩa duy nhất là `com.thegioinuoc.vn.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` với `protectionLevel=0x2` (signature).

## 3. Bề mặt thành phần công khai (`exported=true`)

Manifest có đúng **11 thành phần `exported=true`**:

| Thành phần | Loại | Điều kiện/intent-filter công khai | Mục đích theo tên + filter | Liên quan quest state/action? |
|---|---|---|---|---|
| `com.cocos.game.AppActivity` | activity | `MAIN` + `LAUNCHER`, `launchMode=2`, `exported=true` | Activity khởi chạy game (Cocos) | Không có API đọc state/action nhiệm vụ; chỉ mở app |
| `com.ew.intl.ui.activity.DeepLinkActivity` | activity | `VIEW` + `DEFAULT`/`BROWSABLE`; `http`/`https` có `autoVerify=true`; scheme `vssj` | Deep link SDK đăng nhập/attribution (`theauth.onelink.me` theo resolver table đã ghi ở Lượt 59) | Không có action/schema nhiệm vụ; không thử gửi intent |
| `com.ew.intl.google.billing.GoogleResultActivity` | activity | `VIEW` + `DEFAULT`/`BROWSABLE`, `ew://presult`, priority 1 | Nhận kết quả Google Play Billing của SDK | Không; chỉ billing |
| `com.facebook.CustomTabActivity` | activity | `VIEW` + `DEFAULT`/`BROWSABLE`, scheme `fb1105581305332923`, `fbconnect://cct.com.thegioinuoc.vn` | Luồng đăng nhập Facebook SDK | Không |
| `com.facebook.FacebookContentProvider` | provider | `exported=true`, authority `com.facebook.app.FacebookContentProvider1105581305332923` | Chia sẻ file của Facebook SDK | Không; không chứa dữ liệu quest |
| `com.appsflyer.MultipleInstallBroadcastReceiver` | receiver | `com.android.vending.INSTALL_REFERRER` | Attribution cài đặt AppsFlyer | Không |
| `com.google.firebase.iid.FirebaseInstanceIdReceiver` | receiver | `com.google.android.c2dm.intent.RECEIVE`, bảo vệ bằng `com.google.android.c2dm.permission.SEND` | Nhận FCM | Không |
| `com.google.firebase.auth.internal.GenericIdpActivity` | activity | `VIEW` + `DEFAULT`/`BROWSABLE`, `genericidp://firebase.auth/` | Luồng đăng nhập liên kết Firebase Auth | Không |
| `com.google.firebase.auth.internal.RecaptchaActivity` | activity | `VIEW` + `DEFAULT`/`BROWSABLE`, `recaptcha://firebase.auth/` | Luồng reCAPTCHA Firebase Auth | Không |
| `com.google.android.gms.auth.api.signin.RevocationBoundService` | service | Bảo vệ bằng permission `com.google.android.gms.auth.api.signin.permission.REVOCATION_NOTIFICATION` | Revocation của GMS Sign-In | Không |
| `androidx.profileinstaller.ProfileInstallReceiver` | receiver | Bảo vệ bằng `android.permission.DUMP`; các action `androidx.profileinstaller.action.*` | Cài/ghi profile baseline | Không |

**Các provider không exported** (không thể query bằng shell thường):

| Provider | `exported` | Authority | Ghi chú |
|---|---:|---|---|
| `com.ew.intl.open.EwFileProvider` | `false` | `com.thegioinuoc.vn.ew.fileprovider` | `grantUriPermissions=true`, chỉ chia sẻ file qua URI được cấp quyền; không trả quest state |
| `com.facebook.internal.FacebookInitProvider` | `false` | `com.thegioinuoc.vn.FacebookInitProvider` | Khởi tạo Facebook SDK |
| `androidx.startup.InitializationProvider` | `false` | `com.thegioinuoc.vn.androidx-startup` | Khởi tạo AndroidX |
| `com.google.firebase.provider.FirebaseInitProvider` | `false` | `com.thegioinuoc.vn.firebaseinitprovider` | Khởi tạo Firebase |

Ngoài ra:

- `com.ew.intl.firebase.EwFireBaseService`, `com.google.firebase.messaging.FirebaseMessagingService`, `com.google.firebase.sessions.SessionLifecycleService`, `com.google.firebase.components.ComponentDiscoveryService` và các service đo lường/analytics khác đều `exported=false`.
- Không có activity/service/provider nào của game/Cocos công khai nhận `DailyTaskInfoRequest`, trả `DailyTaskInfoResponse`, nhận `DrawDailyTaskRewardRequest` hoặc nhận `JumpModuleId`/route nội bộ.
- Các deep link công khai là của SDK đăng nhập/attribution/billing/Firebase Auth; không có tài liệu/contract nào cho thấy chúng nhận tham số nhiệm vụ. Không gửi thử intent trong lượt này.

## 4. Đối chiếu với yêu cầu kiến trúc và DailyQuest flow

| Yêu cầu trong `02-KienTruc.md` / DailyQuest flow | Bề mặt công khai đã kiểm tra | Đánh giá |
|---|---|---|
| Đọc snapshot nhiệm vụ atomic khi bảng nhiệm vụ đóng (`DailyTaskInfoResponse`, `dailyTask[]`: `id`, `progress`, `targetProgress`, `rewardClaimed`) | Không có public API/SDK/provider/service exported nào trả dữ liệu này | **Unsupported** — chỉ là protocol/route nội bộ client được rà trong bundle, chưa có transport công khai |
| Theo dõi cập nhật/reset live (`SCDailyTaskUpdate`, `SCDailyTaskReset`, `SCDailyWeeklyReset`) | Không có receiver/service/broadcast exported nào phát hoặc nhận các event này cho app khác; FCM chỉ là kênh push SDK chung | **Unsupported** |
| Gửi semantic action như nhận thưởng (`DrawDailyTaskRewardRequest`) hoặc điều hướng (`JumpProxy.jumpToModule`) | Không có component công khai nhận action/route; exported chỉ có launcher/deep link SDK/billing/auth | **Unsupported** — không được suy diễn từ route nội bộ |
| Định danh server/character/session/period, idempotency, receipt, đối soát sau action | Không tìm thấy contract/tài liệu nào trong manifest/workspace đã khảo sát | **Chưa biết / chưa xác minh** |
| Vòng đời, foreground, package/version, ANR, điều khiển BlueStacks | Đã xác minh qua ADB ở các lượt trước; chỉ là transport/discovery | **Đã có, không phải quest data/control** |

Liên hệ trực tiếp với `IGameStateReader`: chưa có nguồn đọc live nào được xác minh nên implementation mặc định phải tiếp tục là `UnverifiedGameStateReader` trả `ReadStatus.Unsupported`, không thay bằng dữ liệu suy đoán từ log/deep-link/route nội bộ.

## 5. Điều đã xác minh và điều chưa biết

### Đã xác minh

- Package `com.thegioinuoc.vn` 1.2.4 (versionCode 14) cài trên thiết bị, chạy `com.cocos.game.AppActivity`; không debuggable.
- Manifest tĩnh xác nhận 11 thành phần `exported=true` và 4 provider nội bộ `exported=false`; không có public API/semantic action nào cho nhiệm vụ trong bề mặt Android của app.
- Các protocol/route nhiệm vụ hiện biết nằm trong bundle Cocos nội bộ; `IGameStateReader` hiện vẫn là `Unsupported`.

### Chưa biết / chưa thể kết luận

- Nhà phát hành có cung cấp API/SDK/intent/IPC riêng cho đối tác hoặc bản test/debug hay không — cần hỏi qua kênh chính thức (Gate 0).
- Hành vi thực tế khi gửi tham số vào các deep link SDK (`DeepLinkActivity`, billing result...) chưa được kiểm thử; không có bằng chứng chúng liên quan quest.
- Nội dung network protocol/server endpoint, chứng chỉ, payload mạng chưa được xem xét trong lượt này (và không nằm trong phạm vi được phép khai thác bằng MITM/hook).
- Không khẳng định tuyệt đối rằng không tồn tại API ở mọi phiên bản hoặc kênh đối tác; kết luận chỉ dựa trên bằng chứng public của bản 1.2.4 đang cài và tài liệu hiện có trong workspace.

## 6. Khuyến nghị và bước tiếp theo

1. **Giữ trạng thái `Unsupported`** cho đọc quest state/gửi semantic action; không dùng deep link/launch intent/billing/FCM để cố thao tác nhiệm vụ.
2. **Gate 0:** gửi yêu cầu chính thức tới nhà phát hành/KAN xin xác nhận API/SDK/IPC/protocol hoặc môi trường test được phép, kèm định danh nhân vật/kỳ, giới hạn tần suất, điều khoản sử dụng và cách đối soát kết quả.
3. Chỉ khi có contract được nhà phát hành hỗ trợ mới triển khai connector đọc snapshot và semantic executor theo `02-KienTruc.md`; không dựng connector dựa trên route nội bộ chưa có transport công khai.
4. Báo cáo này không thay đổi source, không chạy build/test; không tạo ECC memory mới vì chưa có kiến thức bền nằm ngoài kết luận đã có trong tài liệu kiến trúc.
