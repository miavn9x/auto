# 07 · Nghiên cứu kỹ thuật Memory, Scanning, Pointer, Reverse Engineering, Android & C# WinForms

- **Ngày lập:** 2026-12-27 · **Người lập:** OpenCode
- **Loại tài liệu:** tài liệu nghiên cứu/đào tạo, **không phải đặc tả tính năng**. Chưa sửa mã nguồn, chưa thêm dependency, chưa chạy build/test.
- **Thứ tự nội dung:** theo ưu tiên của đại lão: Process Memory → Memory Scanning → Pointer Analysis → Reverse Engineering → Android Memory → C# / WinForms Integration. Nhóm Memory Management (nền tảng) và bộ công cụ được lồng vào đầu/cuối tương ứng.

> **Ranh giới bắt buộc của AutoDock (AGENTS.md + AI-Memory.md):**  
> AutoDock **không được** dùng macro, tọa độ, chụp/quét màn hình, OCR, pixel matching, accessibility/UI-tree, đọc/ghi RAM, debugger, `/proc/[pid]/mem`, hook, root hay Frida để suy ra trạng thái quest hoặc thực hiện gameplay. Ngoại lệ hẹp duy nhất: `CloseEventBanner`, `RestartAfterOtherDeviceLogin`, điều hướng thủ công để chép tên quest trong catalog. Chưa có connector/executor game đã xác minh → mặc định `Unsupported`, ADB chỉ là transport/discovery, mọi thao tác ADB/game theo serial đi qua `DeviceOperationCoordinator`.  
>  
> Toàn bộ kỹ thuật dưới đây chỉ để **học trên tiến trình mẫu tự tạo / APK tự build / binary tự biên dịch** (exercise lab). Không mở rộng sang game hoặc phần mềm bên thứ ba. Trạng thái đã xác nhận đến 2026-12-27: package game 1.2.4 là bản release **không debuggable**; `run-as`, đọc `/proc/[pid]/mem`, `tcpdump` bị chặn; root BlueStacks đang tắt; chỉ **Process Monitoring qua ADB** được xác nhận hoạt động; reader quest live vẫn `Unsupported`.

## 0. Memory Management — nền tảng

Nhóm 1 trong danh sách gốc; đây là nền để hiểu Process Memory, Scanning và Android Memory.

| Khái niệm | Bản chất kỹ thuật | Gắn với thực hành |
|---|---|---|
| Memory Mapping | Ánh xạ vùng nhớ ảo (file hoặc anonymous/paging file) vào không gian địa chỉ process; truy cập qua virtual address, OS tự phân giải page hiện diện hay chưa | `mmap`/`MapViewOfFile`; `MemoryMappedFile` trong C#; `/proc/[pid]/maps` trên Android |
| MemoryMappedFile | File hoặc vùng nhớ do OS quản lý, map vào địa chỉ ảo; nhiều process có thể cùng map một file/name để chia sẻ dữ liệu | `MemoryMappedFile.CreateFromFile` / `CreateOrOpen` / `CreateViewAccessor`; named map trên Windows dùng tên toàn cục (có thể prefix `Local\` / `Global\`) |
| Shared Memory | Vùng nhớ ánh xạ chung giữa các process; đồng bộ bằng mutex/semaphore/event hoặc cơ chế riêng; không tự động khóa | Windows: file mapping + `Mutex`; Linux/Android: POSIX shm / ashmem / memfd (cần quyền phù hợp) |
| Virtual Memory | Mỗi process có không gian địa chỉ ảo riêng; page được map ra physical memory hoặc page file; OS quản lý bảo vệ, demand paging, copy-on-write | Windows x64: vùng user-mode thấp (địa chỉ canonical thấp hơn ~128 TB), kernel ở nửa trên; mỗi page 4 KB (lớn hơn nếu dùng large pages) |
| Memory Allocation | Cấp phát heap (malloc/HeapAlloc/new/GC heap .NET) hoặc cấp vùng ảo trực tiếp (`VirtualAlloc`/`mmap`) | Heap có allocator riêng: Windows NT heap/segment heap; Android Bionic dùng Scudo (mặc định từ Android 11); địa chỉ heap thay đổi mỗi lần chạy |
| Memory Protection | Thuộc tính từng vùng/page: đọc/ghi/thực thi, guard page, no-access, copy-on-write | Windows: `PAGE_READONLY`, `PAGE_READWRITE`, `PAGE_EXECUTE_READ`, `PAGE_GUARD`, `PAGE_NOACCESS`; Linux/Android: `r/w/x/p/s` trong maps; `mprotect`/`VirtualProtectEx` |
| Memory Layout | Cách xếp vùng: ảnh module (PE/ELF), heap, stack, mapped files, vùng anonymous, vdso, thread stack | Windows: PE image các module + heap + stack từng thread; Android: ELF/ZIP frame (APK), ART boot image, anon dalvik/scudo, `[stack]`, `[vdso]` |

Điểm cần khắc cốt: **địa chỉ ảo không ổn định giữa các lần chạy** (ASLR, allocator), đó là lý do sinh ra pointer scan/pointer chain. Mọi vùng nhớ đều có quyền truy cập; đọc vùng không có quyền sẽ lỗi hoặc trả false, không phải "rỗng".

## 1. Process Memory (ưu tiên 1)

### 1.1 Mô hình process và handle trên Windows

- Process sở hữu: virtual address space riêng, handle table, threads, token bảo mật, module (PE image) đã map.
- User-mode không thể đọc trực tiếp bộ nhớ process khác nếu không có handle đủ quyền; kernel kiểm tra quyền mỗi lần gọi API.
- `OpenProcess(dwDesiredAccess, bInheritHandle, pid)` trả về handle. Các quyền hay dùng:
  - `PROCESS_VM_READ` (0x0010) — đọc bộ nhớ (`ReadProcessMemory`).
  - `PROCESS_VM_WRITE` (0x0020) + `PROCESS_VM_OPERATION` (0x0008) — ghi bộ nhớ (`WriteProcessMemory`).
  - `PROCESS_QUERY_INFORMATION` (0x0400) hoặc `PROCESS_QUERY_LIMITED_INFORMATION` (0x1000) — `VirtualQueryEx`.
  - `SYNCHRONIZE` — chờ tiến trình.
- `OpenProcess` có thể thất bại `ERROR_ACCESS_DENIED` (5) khi: process target chạy quyền/integrity level cao hơn, là protected process (kể cả PPL anti-cheat), đã thoát, hoặc tiến trình gọi thiếu đặc quyền.
- **Process Handle:** là con trỏ trong bảng handle của process gọi, tham chiếu tới kernel object `EPROCESS` của tiến trình đích. Handle có bộ đếm tham chiếu; phải `CloseHandle` đúng một lần mỗi handle có sở hữu. Pseudo handle (`GetCurrentProcess()` trả `(HANDLE)-1`) không cần đóng. `.NET` có sẵn `Microsoft.Win32.SafeHandles.SafeProcessHandle`; `Process.Handle` trả `IntPtr` do đối tượng `Process` quản lý — **không** tự bọc `SafeProcessHandle(..., ownsHandle: true)` rồi dispose kẻo đóng kép.
- Kiến trúc: app x64 đọc process x64 bình thường; tiến trình 32-bit (WOW64) có giới hạn địa chỉ 4 GB và cấu trúc `MEMORY_BASIC_INFORMATION` hẹp hơn, không đọc được vùng trên 4 GB của process 64-bit. Lab x64 nên để app x64.

### 1.2 `ReadProcessMemory` / `WriteProcessMemory` / `VirtualQueryEx`

- `ReadProcessMemory(hProcess, lpBaseAddress, lpBuffer, nSize, &bytesRead)`: trả nonzero nếu thành công; nếu chỉ đọc được một phần (thường do chạm ranh giới vùng/trang) hàm có thể trả fail với `bytesRead < nSize`. Luôn kiểm tra cả return và số byte. Không nên gọi một lần cho cả vùng lớn; chia theo region/chunk và xử lý phần lỗi.
- `WriteProcessMemory`: cùng cơ chế; ghi vào trang read-only sẽ fail, trừ khi đổi protection (`VirtualProtectEx`) — kỹ thuật nâng cao, không cần cho lab cơ bản.
- `VirtualQueryEx(hProcess, address, &mbi, sizeof(mbi))`: trả số byte đã ghi vào `MEMORY_BASIC_INFORMATION` (0 = fail). Địa chỉ được làm tròn xuống biên trang. Duyệt vùng bằng cách cộng `BaseAddress + RegionSize` tới khi hết không gian/không query được nữa.
- Các trường `MEMORY_BASIC_INFORMATION`: `BaseAddress`, `AllocationBase`, `AllocationProtect`, `RegionSize`, `State` (`MEM_COMMIT=0x1000`, `MEM_RESERVE=0x2000`, `MEM_FREE=0x10000`), `Protect` (bit thấp 0xFF là quyền; `PAGE_GUARD=0x100`), `Type` (`MEM_IMAGE=0x1000000`, `MEM_MAPPED=0x40000`, `MEM_PRIVATE=0x20000`).
  - Quyền đọc cơ bản: `PAGE_READONLY=0x02`, `PAGE_READWRITE=0x04`, `PAGE_WRITECOPY=0x08`, `PAGE_EXECUTE_READ=0x20`, `PAGE_EXECUTE_READWRITE=0x40`, `PAGE_EXECUTE_WRITECOPY=0x80`.
  - Quyền ghi: 0x04, 0x08, 0x40, 0x80. Luôn loại `PAGE_GUARD` và `PAGE_NOACCESS` (0x01) trước khi đọc.
- Module base: `Process.MainModule.BaseAddress` (cần quyền), hoặc `EnumProcessModulesEx`/`CreateToolhelp32Snapshot` để liệt kê module và vùng `MEM_IMAGE`. Với lab chỉ cần `VirtualQueryEx` + lọc `MEM_IMAGE`/`MEM_PRIVATE`.

### 1.3 Mẫu P/Invoke + SafeHandle (C#/.NET 10)

```csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

internal static class NativeMethods
{
    public const uint PROCESS_VM_READ = 0x0010, PROCESS_VM_WRITE = 0x0020,
        PROCESS_VM_OPERATION = 0x0008, PROCESS_QUERY_INFORMATION = 0x0400;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern SafeProcessHandle OpenProcess(uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern unsafe bool ReadProcessMemory(SafeProcessHandle hProcess,
        void* lpBaseAddress, void* lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nuint VirtualQueryEx(SafeProcessHandle hProcess, nint lpAddress,
        out MEMORY_BASIC_INFORMATION lpBuffer, nuint dwLength);
}

[StructLayout(LayoutKind.Sequential)]
public struct MEMORY_BASIC_INFORMATION
{
    public nint BaseAddress;        // x64: 8 byte; pad 4 sau AllocationProtect
    public nint AllocationBase;
    public uint AllocationProtect;
    public nuint RegionSize;
    public uint State;
    public uint Protect;
    public uint Type;
}
// Trên x64, Marshal.SizeOf<MEMORY_BASIC_INFORMATION>() = 48 (khớp native sizeof).

public sealed unsafe class ProcessMemoryReader : IDisposable
{
    private readonly SafeProcessHandle _handle;
    private ProcessMemoryReader(SafeProcessHandle handle) => _handle = handle;
    public SafeProcessHandle Handle => _handle; // chỉ dùng cho P/Invoke, không Dispose qua property này

    public static ProcessMemoryReader Open(int pid, bool write = false)
    {
        uint access = NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_QUERY_INFORMATION;
        if (write) access |= NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_VM_OPERATION;
        SafeProcessHandle h = NativeMethods.OpenProcess(access, false, (uint)pid);
        if (h.IsInvalid)
        {
            int err = Marshal.GetLastWin32Error();
            h.Dispose();
            throw new Win32Exception(err);
        }
        return new ProcessMemoryReader(h);
    }

    public bool TryRead(nint address, Span<byte> buffer, out int bytesRead)
    {
        fixed (byte* p = buffer)
        {
            bool ok = NativeMethods.ReadProcessMemory(
                _handle, (void*)address, p, (nuint)buffer.Length, out nuint n);
            bytesRead = checked((int)n);
            return ok && bytesRead == buffer.Length;
        }
    }

    public bool TryRead<T>(nint address, out T value) where T : unmanaged
    {
        Span<byte> buf = stackalloc byte[Unsafe.SizeOf<T>()];
        if (!TryRead(address, buf, out _)) { value = default; return false; }
        value = MemoryMarshal.Read<T>(buf);
        return true;
    }

    public void Dispose() => _handle.Dispose();
}
```

### 1.4 Liệt kê vùng nhớ

```csharp
public readonly record struct MemoryRegion(
    nint BaseAddress, nuint Size, uint State, uint Protect, uint Type, nint AllocationBase)
{
    public bool IsCommitted => State == 0x1000;
    public bool IsReadable => IsCommitted && (Protect & 0x100) == 0 &&
        (Protect & 0xFF) is 0x02 or 0x04 or 0x08 or 0x20 or 0x40 or 0x80;
    public bool IsWritable => IsCommitted && (Protect & 0x100) == 0 &&
        (Protect & 0xFF) is 0x04 or 0x08 or 0x40 or 0x80;
}

public static IEnumerable<MemoryRegion> EnumerateRegions(ProcessMemoryReader reader, nint start = 0)
{
    nuint mbiSize = (nuint)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();
    nuint address = (nuint)start;
    while (address <= (nuint)nint.MaxValue)
    {
        if (NativeMethods.VirtualQueryEx(reader.Handle, (nint)address, out var mbi, mbiSize) == 0)
            yield break;
        yield return new MemoryRegion(mbi.BaseAddress, mbi.RegionSize, mbi.State,
            mbi.Protect, mbi.Type, mbi.AllocationBase);

        nuint next = (nuint)mbi.BaseAddress + mbi.RegionSize;
        if (next <= address) yield break;          // bảo vệ overflow / vòng lặp vô hạn
        address = next;
    }
}
```

Cách đọc kết quả: `MEM_IMAGE` là ảnh PE/module; `MEM_PRIVATE` chứa heap, stack, vùng cấp phát ẩn; `MEM_MAPPED` là file mapping. Vùng `PAGE_GUARD` bị OS dùng để phát hiện tràn stack/heap — chạm vào sẽ sinh exception, không đọc trực tiếp.

## 2. Memory Scanning (ưu tiên 2)

### 2.1 Nguyên lý chung

- Giá trị số được lưu **little-endian** (x86/x64/ARM64): `int 1234` → 4 byte `D2 04 00 00`; `double 1.0` → `00 00 00 00 00 00 F0 3F`; `float 1.0` → `00 00 80 3F`.
- First scan: đọc các vùng `MEM_COMMIT` + readable (+ thường lọc writable/private để giảm false positive), tìm các vị trí khớp pattern; kết quả là danh sách địa chỉ (candidate list), **không** giữ toàn bộ bộ nhớ.
- Next scan: chỉ đọc lại các địa chỉ candidate, so sánh giá trị mới với giá trị cũ/điều kiện; loại dần candidate. Scan càng nhiều bước, candidate càng ít.
- Hiệu năng: đọc theo chunk lớn (256 KB–4 MB), tái dùng buffer (`ArrayPool<byte>`), quét aligned (4 byte cho int32/float, 8 byte cho int64/double, 2 byte cho int16) trừ khi cần unaligned; song song theo vùng nếu cần nhưng kết quả phải gộp deterministically; luôn có `CancellationToken`.
- Né false positive: so khớp nhiều loại/giá trị, kết hợp điều kiện (increased rồi unchanged), hoặc đối chiếu qua debugger trên lab của mình.

### 2.2 Exact Value Scan

```csharp
public static List<nint> ExactInt32Scan(ProcessMemoryReader r, int value,
    bool writableOnly, CancellationToken ct)
{
    var hits = new List<nint>();
    byte[] buffer = ArrayPool<byte>.Shared.Rent(1 << 20); // 1 MiB, bội số của 4
    byte[] pattern = BitConverter.GetBytes(value);
    try
    {
        foreach (var region in r.EnumerateRegions())
        {
            if (!region.IsReadable) continue;
            if (writableOnly && !region.IsWritable) continue;

            for (ulong off = 0; off + 4 <= region.Size; off += (ulong)buffer.Length)
            {
                ct.ThrowIfCancellationRequested();
                int toRead = (int)Math.Min((ulong)buffer.Length, region.Size - off);
                nint addr = region.BaseAddress + (nint)off;
                if (!r.TryRead(addr, buffer.AsSpan(0, toRead), out int got) || got < 4)
                    continue;

                ReadOnlySpan<byte> span = buffer.AsSpan(0, got);
                for (int i = 0; i + 4 <= span.Length; i += 4) // aligned 4 byte
                    if (span.Slice(i, 4).SequenceEqual(pattern))
                        hits.Add(addr + i);
            }
        }
    }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
    return hits;
}
```

Lưu ý: nếu cần tìm pattern vắt qua ranh giới chunk (AOB scan, byte array), chunk sau phải đọc chồng `pattern.Length - 1` byte trước đó. Với giá trị 4 byte aligned, chunk 1 MiB là bội số của 4 nên không hụt.

### 2.3 Unknown Initial Value Scan và các kiểu so sánh

- First scan "Unknown initial value": không có giá trị trước; chụp lại toàn bộ candidate (địa chỉ + giá trị hiện tại/byte) trên mỗi đơn vị kiểu dữ liệu được chọn (thường 1/2/4/8 byte; float/double tùy chọn). Vì không biết giá trị, candidate list ban đầu gần như **mọi** vị trí aligned trong vùng lọc → tốn RAM/thời gian; phải giới hạn vùng, kiểu dữ liệu, alignment.
- Next scan: đọc lại cùng tập địa chỉ, so sánh với snapshot trước (hoặc với giá trị first scan nếu chọn "same as first"):
  - **Increased / Decreased:** giá trị hiện tại > / < giá trị trước (chỉ có nghĩa với kiểu số).
  - **Changed / Unchanged:** khác / giống giá trị trước. Với float/double nên so theo `epsilon` nếu giá trị được tính toán lại; với byte/int so sánh chính xác.
- Triển khai tiết kiệm: lưu song song `int[] addresses` + giá trị snapshot dạng mảng byte; lọc in-place và rút gọn kích thước; nhóm theo kiểu để so sánh đúng.
- "Changed value by ..." / "Increased value by ..." (CE) chỉ là biến thể thêm ngưỡng delta.

```csharp
public enum ChangeKind { Changed, Unchanged, Increased, Decreased }

public static bool Matches(ChangeKind k, long prev, long cur) => k switch
{
    ChangeKind.Changed => cur != prev,
    ChangeKind.Unchanged => cur == prev,
    ChangeKind.Increased => cur > prev,
    ChangeKind.Decreased => cur < prev,
    _ => false
};

public static bool Matches(ChangeKind k, float prev, float cur, float eps = 1e-4f)
{
    float d = MathF.Abs(cur - prev);
    return k switch
    {
        ChangeKind.Changed => d > eps,
        ChangeKind.Unchanged => d <= eps,
        ChangeKind.Increased => cur > prev + eps,
        ChangeKind.Decreased => cur < prev - eps,
        _ => false
    };
}
```

### 2.4 Pointer Scan & Pointer Chain

- Vấn đề: giá trị (ví dụ Gold) nằm trong object trên heap; địa chỉ heap đổi mỗi lần chạy (ASLR + allocator). Con trỏ tĩnh trong module (global/static) giữ địa chỉ object, nhưng bản thân vị trí global chỉ dịch theo module base — mà module base cũng đổi do ASLR.
- **Pointer chain:** đường đi dạng `module + staticOffset → [addr1 + off1] → ... → field`. Mỗi mũi tên là một lần dereference (đọc con trỏ); offset cuối cùng trỏ tới field trong struct. Khi resolve, lấy base thực của module lúc chạy + staticOffset, dereference lần lượt, cộng offset field.
- **Pointer scan (tìm ngược):**
  1. Có địa chỉ đích `T` (từ exact scan) cần tìm đường tới.
  2. Dựng **reverse pointer map**: quét các vùng nhớ readable, với mỗi slot aligned (4/8 byte), nếu giá trị `V` tại slot nằm trong không gian địa chỉ hợp lệ thì ghi nhận `V → slot`. Map kích thước có thể rất lớn; giới hạn khoảng giá trị, alignment, vùng.
  3. BFS/lặp tầng: tầng 1 = các slot chứa `T`; tầng 2 = các slot chứa địa chỉ của các slot tầng 1; … tối đa `maxLevel` (thường 3–7). Điểm dừng là slot nằm trong module (static base) hoặc vùng ổn định.
  4. **Offset:** giữa hai tầng, slot con có thể là một field nằm lệch trong struct so với con trỏ cha; CE biểu diễn bằng offset cộng vào con trỏ trước khi dereference (ví dụ `[ptr + 0x10]`). Vì vậy map cần cho phép offset trong khoảng `maxOffset` (thường vài KB) hoặc chuẩn hóa slot theo `BaseAddress` của vùng cấp phát.
  5. **Lọc/giảm nhiễu:** loại path bắt đầu từ stack (biến cục bộ chết sau khi hàm return), loại slot nằm trong vùng tạm, ưu tiên path ngắn và xuất phát từ module; giới hạn số slot/level.
  6. **Xác minh:** lưu chain (`module tên + staticOffset + các offset`), tắt/mở lại target, tìm lại địa chỉ field bằng chain và so giá trị. Chỉ chain sống sót qua nhiều lần restart mới coi là ổn định. Đổi allocator/GC có thể làm path cũ chết.
- Lưu ý: pointer scan trên heap là kỹ thuật **duyệt bộ nhớ tiến trình**; trong lab chỉ dùng target tự viết, không dùng cho game theo quy tắc AutoDock.

```csharp
// Resolve: moduleBase + staticOffset chứa địa chỉ object (hoặc object lồng nhau)
// offsets derived from pointer scan; fieldOffset là offset của field trong object cuối.
public static nint ResolveField(ProcessMemoryReader r, nint moduleBase,
    ReadOnlySpan<int> pointerOffsets, int finalOffset)
{
    nint addr = moduleBase;
    foreach (int off in pointerOffsets)
    {
        if (!r.TryRead<nint>(addr + off, out nint next) || next == 0)
            throw new InvalidOperationException("Chuỗi con trỏ không đọc được.");
        addr = next;
    }
    return addr + finalOffset;
}
```

### 2.5 Address Filtering

Bộ lọc địa chỉ/vùng dùng chung cho mọi kiểu scan:
- Vùng: chỉ `MEM_COMMIT`, đọc được; tùy mục tiêu chọn `MEM_PRIVATE`/writable (heap) hoặc toàn bộ readable; loại `PAGE_GUARD`, `PAGE_NOACCESS`, vùng quá lớn nếu muốn giới hạn.
- Khoảng địa chỉ: start/stop; module-relative range (ví dụ `moduleBase .. moduleBase + SizeOfImage`).
- Alignment theo kiểu dữ liệu; với unknown scan nên quét 4 byte aligned để giảm 4–8 lần khối lượng.
- Kiểu dữ liệu rõ ràng (int32 khác int64 khác float): so sánh bit đúng kiểu; AOB pattern (writemask cho wildcard nibble/byte) khi tìm mảng byte/struct.
- Bộ lọc giá trị (min/max), lọc "có thể là con trỏ" cho pointer scan (giá trị rơi vào vùng nhớ readable/committed), và lọc loại trừ (stack, module, vùng mapped file).
- After-filter: loại candidate nằm trong vùng chỉ đọc nếu bạn cần ghi/giám sát thay đổi; gộp candidate trùng lặp; với float/double lọc `NaN`/`Infinity` khi không mong muốn.

## 3. Pointer Analysis & Object Structure (ưu tiên 3)

- **Pointer analysis tĩnh vs động:** tĩnh phân tích mã để suy ra kiểu con trỏ/offset; động quan sát giá trị thực trong bộ nhớ lab (ReClass.NET/x64dbg). Hai hướng bổ sung nhau: xác nhận offset bằng code/struct rồi kiểm chứng bằng cast thử trong ReClass.
- **Object structure:** object C++ trên MSVC x64 thường có `vptr` (con trỏ bảng hàm ảo) ở offset 0 nếu đa hình; tiếp theo là các field theo thứ tự khai báo, căn chỉnh theo **alignment tự nhiên** (char 1, short 2, int/float 4, pointer/int64/double 8), padding chèn giữa; kích thước struct bội của alignment lớn nhất. `#pragma pack` có thể bỏ padding. Đa kế thừa có nhiều `vptr` (mỗi base class đa hình một bảng); virtual inheritance phức tạp hơn (vbtable/vtt), nên tránh ngay từ đầu.
- **Bảng hàm ảo (vtable/vftable):** là mảng con trỏ hàm theo thứ tự khai báo `virtual`; RTTI trên MSVC x64 nằm ngay trước vftable (ô `-8` → CompleteObjectLocator → TypeDescriptor). Tên type đọc được khi bật RTTI; stripped binary có thể mất/xáo trộn. Trên Itanium ABI (Linux/Android native) layout vptr/offset-to-top/RTTI ở đầu object — khác MSVC.
- **Container/field phổ biến:** `std::vector<T>` thường 3 con trỏ (begin/end/capacity), `std::string` có SSO (bố cục phụ thuộc implementation: MSVC/libstdc++/libc++ khác nhau); .NET object có object header + method table + field, GC có thể di chuyển → địa chỉ object không ổn định, đừng dùng chain kiểu này cho lab .NET. String UTF-16 (Windows) vs UTF-8/UTF-16 tùy runtime.
- **ReClass.NET:** dựng cây node `Class` → `Pointer`/`Array`/`VTable`/field; nhập base = `module + staticOffset` (từ pointer scan) hoặc địa chỉ đối tượng; xem hiển thị offset byte và kiểu; lưu `.rcnet` để so sánh qua lần chạy.
- **Data type identification:** thử nghiệm định dạng: int32 nhỏ thường có byte cao 00; float nhìn IEEE-754 (1.0f = `3F 80 00 00` little-endian `00 00 80 3F`); con trỏ trỏ vào vùng nhớ committed hợp lệ; string ASCII/UTF-16; byte flag; đổi giá trị trên target lab để xem field nào biến động. Không đoán duy nhất từ một mẫu — cần nhiều quan sát + kiểm chứng.
- **Memory offset analysis:** khi có source/PDB tự build, đối chiếu `offsetof`/`Marshal.OffsetOf`/debug layout với kết quả ReClass; lưu ý thứ tự/xen kẽ field có thể đổi giữa Debug/Release, x86/x64, compiler; x64 pointer 8 byte làm lệch offset call convention (shadow space) nhưng không ảnh hưởng padding struct ngoài quy tắc alignment.

## 4. Reverse Engineering (ưu tiên 4)

### 4.1 Static vs Dynamic Analysis

| Hướng | Công cụ | Khi dùng | Hạn chế |
|---|---|---|---|
| Static | Ghidra, IDA Free, x64dbg disassembler, `objdump`/`llvm-objdump`, `readelf`, `strings` | Không cần chạy target; vẽ call graph, xref, decompile, tìm string/hằng số, hiểu thuật toán/layout | Stripped/packed binary khó; tên hàm mất; đọc assembly thay vì source |
| Dynamic | x64dbg, WinDbg, ReClass.NET, System Informer, Cheat Engine debugger, Android Studio Profiler/LLDB | Quan sát hành vi thật, giá trị runtime, breakpoint, call stack, thay đổi bộ nhớ | Chỉ thấy đường thực thi đang chạy; anti-debug/anti-tamper; phụ thuộc môi trường chạy |

Quy trình lab điển hình: chạy target lab → xác định dữ liệu đổi bằng mắt/log → scan tìm địa chỉ → hardware breakpoint/write watchpoint trên địa chỉ đó để bắt hàm ghi ("find what writes") → mở hàm trong Ghidra/x64dbg để đọc logic và struct → đối chiếu offset.

### 4.2 Disassembly x86/x64 và ARM64

- **x86/x64 (Intel syntax phổ biến trên Windows):** register đa dụng `RAX..R15`, `RIP` (con trỏ lệnh), `RSP` (đỉnh stack), `RBP` (frame pointer), `RFLAGS`; bản 32-bit `EAX..`, bản 8/16-bit con. Windows x64 calling convention: 4 tham số đầu `RCX, RDX, R8, R9`; trả về `RAX`; 32 byte shadow space dành cho callee; `RBX, RBP, RDI, RSI, RSP, R12–R15` được callee giữ; tham số float/double dùng `XMM0–XMM3`, trả về `XMM0`. Stack phải căn 16 byte trước `CALL`. Lệnh hay gặp: `MOV`, `LEA`, `ADD/SUB/IMUL/IDIV`, `CMP/TEST` + `JE/JNE/JG/JL...`, `CALL/RET`, `JMP`, `PUSH/POP`, `AND/OR/XOR/SHL/SHR`.
- **ARM64 (AArch64, Android):** 31 thanh ghi đa dụng `X0–X30` (dùng `W0–W30` cho 32-bit), `SP`, `PC`; SIMD/FP `V0–V31` (byte/halfword/single/double `B/H/S/D`); `X29` frame pointer, `X30` link register, `X19–X28` callee-saved. Quy ước AAPCS64: 8 tham số đầu `X0–X7`, trả về `X0`; `BL` ghi địa chỉ trả về vào `X30`; `RET` nhảy về `X30`; lệnh cố định 4 byte. Lệnh hay gặp: `LDR/STR`, `LDP/STP` (cặp), `MOV`, `ADD/SUB`, `MUL`, `ADRP`+`ADD` (tính địa chỉ page-relative cho chuỗi/hàm/global), `B`, `BL`, `BR`, `BLR`, `RET`, `CBZ/CBNZ`, `TBZ/TBNZ`, `CSEL/CSET`, `CMP` + condition suffix. Android thường biên dịch `arm64-v8a` little-endian; Ghidra/IDA chọn ngôn ngữ AARCH64 LE.
- Ghidra: disassembly + decompiler cho nhiều kiến trúc; headless (`analyzeHeadless`) chạy script tự động; xác định hàm `main`, `JNI_OnLoad`, xref tới string. IDA Free: bản miễn phí giới hạn tính năng/kiến trúc so với IDA Pro; đủ cho lab cơ bản. x64dbg: disassembler + debugger đồng thời.

### 4.3 Debugging

- Breakpoint phần mềm: ghi `0xCC` (`INT3`) đè lên byte đầu lệnh; debugger xử lý exception rồi khôi phục byte. Breakpoint phần cứng: dùng thanh ghi debug `DR0–DR3` + `DR7` (tối đa 4, hỗ trợ watchpoint ghi/đọc/thực thi); watchpoint bộ nhớ phát hiện lệnh đọc/ghi vào địa chỉ. Single-step dùng trap flag (`TF`) trong `RFLAGS`.
- Quan sát: instruction pointer, register, cờ, call stack, memory dump, module list; stepping vào/qua (`Step Into/Over`), chạy tới địa chỉ/return. Windows user-mode: x64dbg; kernel/crash dump/TTD: WinDbg; .NET: WinDbg + SOS hoặc debugger managed.
- Debugging Android native: LLDB (NDK) kết hợp `lldb-server`/`run-as` chỉ với app tự build debuggable; app release không attach được qua JDWP/run-as. Android Studio debugger dùng JDWP cho Java/Kotlin (debug build), LLDB cho native. Tuyệt đối không dùng cho game.
- Pháp lý/đạo đức: chỉ binary tự viết hoặc được phép; không vượt qua anti-cheat/bảo vệ bản quyền.

### 4.4 Object structure analysis & data types

Phương pháp: (1) tạo object trên target lab; (2) tìm vùng nhớ chứa giá trị đặc trưng (ví dụ chuỗi tên duy nhất trong struct) trong ReClass; (3) quét các con trỏ trỏ ngược vào vùng đó để tìm con trỏ cha; (4) dựng cây node; (5) đối chiếu offset với source lab; (6) xác nhận kiểu từng field bằng cách đổi giá trị và quan sát byte thay đổi. Với RTTI/vtable: đọc con trỏ ở offset 0, xem các mục trỏ vào `.text`, xref tới hàm ảo trong disassembler.

## 5. Android Memory (ưu tiên 5)

### 5.1 Android Process Model

- Nền Linux: mỗi app (UID riêng), process sandbox + SELinux domain (ví dụ `untrusted_app`); process app thường được `zygote64`/`zygote` fork, không exec mới. App chạy trên ART (Android Runtime): bytecode DEX được AOT biên dịch sang native (dex2oat) và/hoặc JIT; thư viện native `.so` nạp qua `System.loadLibrary`.
- App native chạy với Bionic libc (không phải glibc), allocator mặc định trên Android hiện đại là Scudo; tên vùng heap trong `/proc/[pid]/maps` thường là `[anon:libc_malloc]`, `[anon:scudo:primary]`, `[heap]`, `[anon:dalvik-...]`, `[stack]`, `[vdso]` (tên chi tiết thay đổi theo phiên bản).
- ABI: `arm64-v8a` (AArch64 64-bit), `armeabi-v7a` (ARM 32-bit, Thumb), `x86_64`/`x86` chủ yếu trên emulator. App 64-bit có process 64-bit; nếu app không có lib 64-bit phù hợp có thể chạy 32-bit trên thiết bị còn hỗ trợ. Phân tích ELF phải biết ABI để chọn ngôn ngữ disassembly.
- Cô lập nhiều lớp: UID, SELinux, seccomp (giới hạn syscall), mount namespace, giới hạn `/proc` hiện đại, package sandbox. Đọc bộ nhớ process khác thường yêu cầu root hoặc app debuggable (cho tooling hợp lệ).

### 5.2 ADB và quyền quan sát

- ADB là transport client–server: `adb devices -l`, `adb -s <serial> shell ...`, `adb push/pull`, `adb logcat`, `adb forward`, `adb jdwp`.
- Lệnh khám phá/quan sát (không đọc bộ nhớ): `adb shell pm list packages -3`, `adb shell pm path <pkg>`, `adb shell dumpsys package <pkg>`, `adb shell dumpsys meminfo <pkg>`, `adb shell ps -A`, `adb shell pidof <pkg>`, `adb logcat --pid=<pid>`.
- `adb root` chỉ chạy khi build là `userdebug`/`eng` (adbd bản đó hỗ trợ); production emulator build thường không. Trên BlueStacks, quyền root là tùy chọn trong Settings → Advanced (hiện `bst.feature.rooting="0"`, instance `enable_root_access="0"`); có thể kiểm tra bằng `adb shell su -c id` khi root bật.
- `adb shell run-as <pkg>` chỉ hoạt động khi APK cài đặt có `android:debuggable="true"` (bản debug) — release APK không debuggable sẽ trả lỗi "Package ... is not debuggable". `adb jdwp` chỉ liệt kê process debuggable.
- Build app lab của mình ở chế độ debug (`debuggable true`, manifest debug), cài lên emulator/thiết bị, khi đó `run-as` truy cập được `/data/data/<pkg>` và tiến trình của chính app (đọc `/proc/self/...` từ trong app bằng native code, hoặc `run-as <pkg> cat /proc/<pid>/maps`).

### 5.3 `/proc/[pid]/maps`, `/proc/[pid]/mem`, root và giới hạn

- `/proc/[pid]/maps` mỗi dòng: `start-end perms offset dev inode pathname`, ví dụ:
  `7b3c000000-7b3c021000 r-xp 00000000 fd:05 1234 /apex/com.android.runtime/lib64/bionic/libc.so`
  `perms`: `r` đọc, `w` ghi, `x` thực thi, `p` private, `s` shared. `pathname` rỗng/`[anon]`/`[anon:...]` là vùng ẩn danh; `[heap]`, `[stack]`, `[vdso]`, `[vvar]`; file `.so`, `.odex/.vdex/.art` (ART boot image), APK (khi native lib/dex được mmap trực tiếp từ APK).
- `/proc/[pid]/mem` là file ảo cho phép đọc/ghi bộ nhớ process qua `pread`/`pwrite`/`lseek` khi có quyền. Quyền được kernel kiểm tra bằng cơ chế ptrace: cùng UID + quan hệ hợp lệ + process demountable (dumpable), hoặc có `CAP_SYS_PTRACE` (root). Trên Android hiện đại, SELinux policy (và một số kernel siết `process_vm_readv`/`/proc/pid/mem`) khiến app thường dân không đọc được process app khác dù cùng UID; `run-as` chỉ mở đường cho app debug của chính mình.
- Root (`su`) cấp quyền đọc `/proc/[pid]/mem`, ptrace attach, dump memory — nhưng **không** biến APK release thành debuggable (`android:debuggable` là thuộc tính manifest/phiên bản cài đặt), không bỏ SELinux/không làm app bên thứ ba tuân thủ quy tắc AutoDock.
- Theo trạng thái dự án đã kiểm chứng: package game 1.2.4 không debuggable, `run-as`/đọc `/proc/<pid>/mem`/`tcpdump` đều bị chặn, root BlueStacks đang tắt → chỉ Process Monitoring qua ADB là khả dụng và được phép; không dùng các kỹ thuật này để suy ra trạng thái quest.
- `dumpsys meminfo <pkg>` cho phân rã bộ nhớ (Java Heap, Native Heap, Code, Stack, Graphics, Private/Shared) — là số liệu giám sát process, không phải nội dung quest.

### 5.4 ELF Analysis (Android native)

- File ELF: `e_ident` (`7F 45 4C 46`, `EI_CLASS=2` cho 64-bit, `EI_DATA=1` little-endian), `e_type` (ET_DYN cho PIE/.so), `e_machine` (`EM_AARCH64=183`), entry point.
- Program headers: `PT_LOAD` các segment R/W/X (quyết định vùng nhớ khi nạp), `PT_DYNAMIC` chứa dynamic table (DT_NEEDED, DT_SYMTAB, DT_STRTAB, DT_RELA, DT_INIT_ARRAY...). Section headers: `.text` (code), `.rodata`, `.data`, `.bss`, `.dynsym`/`.dynstr` (ký hiệu export/import), `.rela.dyn`/`.rela.plt` (relocation AArch64: `R_AARCH64_RELATIVE`, `GLOB_DAT`, `JUMP_SLOT`), `.init_array`/`.fini_array` (con trỏ hàm khởi tạo/hủy).
- Ký hiệu `JNI_OnLoad` export để runtime gọi khi `System.loadLibrary`; các hàm JNI khác có thể export tên `Java_<mangled>` hoặc đăng ký động bằng `RegisterNatives` (khi đó `.dynsym` có thể chỉ có `JNI_OnLoad`; tìm bảng `JNINativeMethod { name, signature, fnPtr }` trong `.data`/`.rodata`). Compiler thường strip `.symtab` nhưng `.dynsym` vẫn còn symbol export.
- APK là ZIP: `AndroidManifest.xml` (binary AXML), `classes*.dex`, `resources.arsc`, `lib/<abi>/*.so`, `assets/`, `META-INF/`; có thể tách nhiều split APK (`base.apk`, `split_config.arm64_v8a.apk`...). Native lib có thể nằm trong APK (`extractNativeLibs=false`, loader mmap thẳng) hoặc được giải nén ra `/data/app/.../lib/arm64/` lúc cài.
- Công cụ: `readelf -h -l -S -d -s -r <file.so>` (hoặc `llvm-readelf`), `llvm-objdump -d --triple=aarch64-linux-android`, `nm -D`; Ghidra/IDA chọn AArch64; `apktool d` xem manifest/resources/smali; `jadx` đọc DEX; Android Studio "Analyze APK" xem cấu trúc/kích thước.

### 5.5 JNI, Native Memory và Android Debugging

- JNI: native method nhận `JNIEnv*` (bảng con trỏ hàm) và `jobject/jclass`; `JNI_OnLoad(JavaVM*, void*)` trả version JNI; `RegisterNatives` gắn tên Java với hàm C. Java heap do ART quản lý (GC có thể di chuyển object — `GetObjectAddress` không phải API ổn định cho native; không nên dùng địa chỉ Java object làm pointer chain). Native heap (malloc/Scudo, mmap) tách khỏi Java heap.
- Công cụ quan sát hợp lệ: `adb shell dumpsys meminfo <pkg>`, logcat, Android Studio Profiler (Memory/CPU/Network) — profiler đầy đủ cần app debuggable hoặc profileable (Android 10+: thẻ `<profileable android:shell="true">`); release production thường không profileable. Native memory profiling cần bản build hỗ trợ, `simpleperf`/Perfetto trên thiết bị lab.
- Android debugging hợp lệ trên app lab: build debug → `adb install -r` → `adb shell am start -D`/Android Studio "Debug app" (JDWP); native: LLDB NDK + `run-as` để chép `lldb-server` vào `/data/local/tmp`, `adb forward`, attach; đọc logcat; phân tích tombstone với `ndk-stack`/`llvm-symbolizer`/`addr2line` khi có symbol.
- Trạng thái môi trường hiện tại (theo handoff): Android Studio 2026.2.3.7 đã cài, Setup Wizard/SDK Emulator đang chờ đại lão hoàn tất; chưa có AVD. Không tự ý cài đặt thêm khi chưa được yêu cầu.

## 6. C# / Windows API & WinForms Integration (ưu tiên 6)

### 6.1 API .NET liên quan

| Thành phần | Vai trò | Điểm cần nhớ |
|---|---|---|
| `System.Diagnostics.Process` | Lấy danh sách process, `Id`, `MainModule`, `Modules`, `WorkingSet64` | `Process.Handle` là handle do component sở hữu; truy cập `Modules`/`MainModule` cần quyền và có thể ném `Win32Exception` |
| P/Invoke (`DllImport`/`LibraryImport`) | Gọi Win32 API từ C# | `SetLastError=true` + `Marshal.GetLastWin32Error()`; `CallingConvention` mặc định Winapi (x64 chỉ có một convention); `bool` cần `[MarshalAs(UnmanagedType.Bool)]` (4 byte); `LibraryImport` (source generator, .NET 7+) yêu cầu khai báo `partial` và không hỗ trợ mọi kiểu marshalling — với `SafeHandle`/`void*` có thể dùng `DllImport` đơn giản, an toàn |
| `SafeHandle` (`SafeProcessHandle`, tự viết `SafeFileHandle`...) | Đóng tài nguyên OS bằng finalizer an toàn, tránh double-free/use-after-free | Kế thừa `SafeHandleZeroOrMinusOneIsInvalid` hoặc dùng loại có sẵn; `ReleaseHandle()` trả `true` nếu `CloseHandle` thành công; `DangerousAddRef/Release` khi cần giữ handle sống qua P/Invoke; không dùng `IntPtr` trần |
| `Marshal` | Chuyển dữ liệu managed ↔ unmanaged | `AllocHGlobal/FreeHGlobal`, `Copy`, `SizeOf<T>`, `PtrToStructure`; ưu tiên `Span`/`MemoryMarshal` cho đường nóng |
| `BinaryReader` / `BinaryWriter` | Đọc/ghi file nhị phân theo thứ tự | Luôn little-endian; thích hợp parse PE/ELF/file; không dùng để đọc process memory (dùng `Span<byte>` + `MemoryMarshal`) |
| `MemoryMappedFile` | File hoặc vùng nhớ chung nhiều process | `CreateFromFile/CreateNew/CreateOrOpen`; `CreateViewAccessor`/`CreateViewStream`; dispose theo thứ tự view → mmf; named map cần đồng bộ mutex |
| `Span<T>` / `Memory<T>` | Cửa sổ nhìn dữ liệu không copy | `Span<T>` là `ref struct` (stack, không qua `await`); `Memory<T>` dùng được async; `stackalloc` giới hạn kích thước; `BinaryPrimitives.ReadInt32LittleEndian` rõ ràng endian; `SearchValues<byte>`/`IndexOf` tìm pattern |
| `Task` / `CancellationToken` / `IProgress<T>` | Chạy nền và phản hồi tiến độ | CPU-bound dùng `Task.Run`; hủy hợp tác bằng token; `Progress<T>` tự post về UI thread; không chặn UI bằng `.Result`/`.Wait()` |
| `Lock`/`SemaphoreSlim` | Tuần tự hóa truy cập dùng chung | Không gọi API quét đồng thời trên cùng một handle/controller; khớp kiểu tuần tự hóa theo serial như `DeviceOperationCoordinator` của AutoDock |

Ví dụ `MemoryMappedFile`:

```csharp
using System.IO.MemoryMappedFiles;

using var mmf = MemoryMappedFile.CreateOrOpen("AutoDock.Lab.Shared", 1 << 20,
    MemoryMappedFileAccess.ReadWrite);
using var view = mmf.CreateViewAccessor(0, 1 << 20, MemoryMappedFileAccess.ReadWrite);
view.Write(0, 12345);
view.Read(0, out int value);
// Đa process: cùng tên map, đồng bộ hóa bằng new Mutex(false, "AutoDock.Lab.Shared.Mutex").
```

### 6.2 Mẫu WinForms async + cancellation (lab)

```csharp
private CancellationTokenSource? _cts;

private async void btnScan_Click(object sender, EventArgs e)
{
    _cts?.Cancel();
    _cts?.Dispose();
    _cts = new CancellationTokenSource();
    CancellationToken ct = _cts.Token;

    var progress = new Progress<ScanProgress>(p =>
    {
        lblStatus.Text = $"{p.RegionsDone}/{p.RegionsTotal} vùng · {p.Hits} kết quả";
        progressBar.Value = p.Percent;
    });

    btnScan.Enabled = false;
    try
    {
        ScanReport report = await Task.Run(() => _scanner.Scan(ct, progress), ct);
        gridHits.DataSource = report.TopHits; // giới hạn số dòng, dùng VirtualMode nếu nhiều
    }
    catch (OperationCanceledException) { lblStatus.Text = "Đã hủy quét"; }
    catch (Exception ex) { MessageBox.Show(ex.Message, "Lỗi quét"); }
    finally { btnScan.Enabled = true; }
}

protected override void OnFormClosed(FormClosedEventArgs e)
{
    _cts?.Cancel();
    _cts?.Dispose();
    base.OnFormClosed(e);
}
```

Quy tắc UI:
- Không chạy scan/đọc bộ nhớ trên UI thread; mọi cập nhật control từ `Progress<T>`/`Invoke`/`BeginInvoke`.
- Chỉ một `ScanSession` tại một thời điểm trên một handle; nút Start/Next/Stop bật/tắt theo trạng thái; hủy token kẹp vào vòng lặp vùng/chunk.
- Giới hạn kết quả hiển thị (ví dụ 10.000 dòng) và dùng `DataGridView.VirtualMode`; snapshot lớn cấp phát ngoài UI, dọn bằng `ArrayPool`/`Dispose`.
- Tách logic thành `IMemorySource`/`IMemoryRegionProvider` + `ScanEngine` thuần, không phụ thuộc WinForms → test bằng buffer tổng hợp trong `tests/AutoDock.Tests` (nếu sau này được phép viết code lab trong repo; không tạo project thứ hai).
- Thực trạng dự án: mọi module phải nằm dưới `src/AutoDock/<Module>/` với namespace `AutoDock.<Module>`; ADB/game op theo serial đi qua `DeviceOperationCoordinator`; nếu có thay đổi source phải chạy `build.cmd verify`/`build.cmd verify test` trong vùng cô lập (hiện tài liệu này chưa chạy build/test và không sửa source).

### 6.3 WinForms integration & giới hạn của AutoDock

Phần "C# WinForms Integration" trong ưu tiên của đại lão được hiểu là **kỹ thuật tích hợp UI async/an toàn** cho công cụ lab; **không** phải yêu cầu gắn đọc RAM vào AutoDock. Theo quy tắc bắt buộc hiện hành, AutoDock không dùng các kỹ thuật trên để suy ra quest state hay gameplay; nếu đại lão muốn thay đổi quy tắc này thì cần quyết định rõ ràng trước và cập nhật `AGENTS.md`/kiến trúc trước khi bàn triển khai. Cho tới lúc đó: không đưa `ProcessMemoryReader`, scan, pointer chain, `/proc/mem`, debugger hay hook vào module sản phẩm; trạng thái game live vẫn trả `Unsupported`; chỉ giữ những gì đã được xác minh (ADB discovery/monitoring, các ngoại lệ hẹp đã ghi).

## 7. Bộ công cụ nghiên cứu (nhóm 7)

| Công cụ | Nền tảng | Dùng để học | Ghi chú/ranh giới |
|---|---|---|---|
| Cheat Engine | Windows x86/x64 | Exact/unknown scan, changed/increased scan, pointer scan, debugger, Lua | Chỉ target lab tự tạo; không dùng cho game/anti-cheat/online; tránh tính năng kernel/DBVM với mục đích vượt bảo vệ |
| x64dbg | Windows | Disassembler + debugger user-mode x86/x64, breakpoint, watchpoint, memory map, module list, plugin/script | Open-source; phù hợp lab 4.3 |
| ReClass.NET | Windows | Dựng lại cấu trúc object/class/vtable từ bộ nhớ process lab; lưu/so sánh layout | Chỉ dùng với target lab; cần quyền đọc bộ nhớ target |
| Ghidra | Đa nền tảng (Java) | Disassembly + decompiler đa kiến trúc (x86/x64/ARM64), headless scripting | Dùng static analysis cho LabTarget và `.so`/APK lab |
| IDA Free | Windows/macOS/Linux | Disassembly/decompiler bản miễn phí, giới hạn tính năng so với IDA Pro | Đủ cho lab cơ bản; cần license/hạn chế đi kèm |
| WinDbg | Windows | User/kernel debugging, crash dump, Time Travel Debugging, SOS cho .NET | Cần kiến thức sâu; phù hợp debug native/.NET lab |
| ADB | Windows/macOS/Linux | Transport Android: shell, logcat, pm, dumpsys, forward, jdwp, push/pull | Trong AutoDock là transport/discovery; tuân thủ quy tắc dự án |
| Android Studio Profiler | Windows/macOS/Linux | CPU/Memory/Network/Energy cho app lab debug/profileable | Không dùng cho package game release |
| System Informer | Windows | Quan sát process/thread/handle/memory map/module, tiện ích mở rộng driver | Bản chất gần Process Hacker; chỉ lab, không can thiệp tiến trình ngoài phạm vi |

Công cụ phụ trợ nên biết: `readelf`/`llvm-readelf`, `llvm-objdump`, `nm`, `jadx`, `apktool`, `ndk-stack`, `llvm-symbolizer`, `aapt2 dump badging`; Android NDK toolchain cho LLDB/objdump. Không cài thêm gì trong lượt này.

## 8. Lab thực hành an toàn & lộ trình

> **Quy tắc lab:** tạo project lab **ngoài repo** (ví dụ dưới `%TEMP%\autodock-lab`) để không vi phạm quy tắc "một project WinForms duy nhất" / "không tạo project ứng dụng thứ hai" trong workspace. Không cài/ chạy gì trong lượt này; đây là hướng dẫn khi đại lão muốn thực hành. Không dùng lab lên game hoặc process không do mình sở hữu.

### Lab A — Process Memory (2–3 giờ)
- Tạo `LabTarget` console: struct `Player { int Level; long Gold; float Speed; }`, biến tĩnh `static Player* gPlayer` (hoặc object cấp phát bằng `new`), vòng lặp đọc phím/console để tăng Level, Gold, Speed.
- Viết `MemoryLab` console C# dùng `OpenProcess` + `VirtualQueryEx` + `ReadProcessMemory` với `SafeProcessHandle`.
- **Đạt:** liệt kê được vùng `MEM_IMAGE` của `LabTarget`, vùng `MEM_PRIVATE` chứa `gPlayer`; đọc đúng `Level/Gold/Speed` tại offset đã biết từ source; không rò handle (kiểm tra handle count trước/sau).

### Lab B — Memory Scanning (3–4 giờ)
- Exact int32 scan tìm `Gold`; next scan Increased/Decreased/Changed/Unchanged; unknown initial value scan cho `Speed` (float, epsilon).
- Thêm lọc writable/private, alignment, `CancellationToken`, `Parallel.ForEach` theo vùng (tùy chọn), báo tiến độ.
- **Đạt:** tìm đúng địa chỉ `Gold` từ nhiều candidate ban đầu; sau 3–4 bước next scan chỉ còn đúng vùng chứa field; hủy scan giữa chừng không treo UI; so sánh hiệu năng chunk 64 KB vs 1 MiB.

### Lab C — Pointer Chain (3–4 giờ)
- Từ địa chỉ `Gold`, dò ngược tìm `gPlayer` (static pointer trong module) bằng reverse pointer map đơn giản hoặc Cheat Engine pointer scan trên LabTarget.
- Ghi chain dạng `LabTarget.exe + staticOffset → offsets → GoldOffset`; resolve bằng `ResolveField`; restart `LabTarget` nhiều lần để kiểm tra ASLR.
- **Đạt:** chain resolve đúng sau ít nhất 3 lần restart; ghi lại đường đi và giải thích từng offset; với ReClass.NET dựng lại struct `Player` khớp source.

### Lab D — Reverse Engineering native/managed (4–6 giờ)
- Biên dịch `LabTarget` bản release x64 (có và không có PDB), phân tích tĩnh bằng Ghidra/IDA Free: tìm `main`, xref tới chuỗi, xác định cấu trúc chương trình; phân tích động bằng x64dbg: đặt hardware write watchpoint lên `Gold`, tìm hàm ghi, đọc assembly sinh ra.
- **Đạt:** mô tả được hàm cập nhật trong assembly x64 và trong pseudo-code decompiler; giải thích 4 thanh ghi tham số đầu + shadow space tại một call site; đối chiếu offset struct từ disassembly với ReClass.

### Lab E — Android Memory/ELF (4–6 giờ, sau khi Setup Wizard xong)
- Tự tạo app Android lab (debug build, Kotlin/Java + native C++ `.so` có `JNI_OnLoad`/`RegisterNatives`), cài lên emulator/thiết bị lab.
- Dùng ADB: `dumpsys meminfo`, logcat; `run-as <pkg>` đọc `/proc/<pid>/maps` của chính app lab; trong native code tự mở `/proc/self/maps` và log vài vùng.
- Pull APK lab, dùng `readelf`/`llvm-objdump`/Ghidra AArch64 phân tích `.so`: tìm JNI export, `.init_array`, relocation; Android Studio Profiler xem memory.
- **Đạt:** giải thích 3 vùng trong `maps` (ELF .so, heap native, `/stack`), tìm được `JNI_OnLoad` trong `.dynsym`, chỉ ra 1 chuỗi xref trong Ghidra ARM64; không đụng package game.

### Lab F — WinForms async UI (2–3 giờ)
- Bọc Lab B/C vào WinForms lab: nút Start/Next/Stop, progress bar, DataGridView VirtualMode, `IProgress<ScanProgress>`, hủy khi đóng form; logic `ScanEngine` tách khỏi UI và có test buffer tổng hợp.
- **Đạt:** UI không đứng hình khi quét; cancel phản hồi < 200 ms trên target lab; đóng form không treo; test engine độc lập pass.

### Lộ trình theo ưu tiên

| Giai đoạn | Nội dung | Nguồn chính | Đầu ra kiểm chứng |
|---|---|---|---|
| 0 (0,5 ngày) | Memory Management + mô hình process | Mục 0–1 | Đọc hiểu `maps`/VirtualQuery; phân biệt committed/reserved/free, protection |
| 1 (2 ngày) | Process Memory | Mục 1 + Lab A | Đọc đúng field LabTarget, liệt kê vùng, handle đúng |
| 2 (2–3 ngày) | Memory Scanning | Mục 2 + Lab B | Exact + unknown + increased/decreased/changed; hủy được |
| 3 (2–3 ngày) | Pointer Analysis | Mục 2.4, 3 + Lab C | Chain ổn định qua restart; struct ReClass |
| 4 (3–4 ngày) | Reverse Engineering | Mục 4 + Lab D + công cụ | Hiểu hàm ghi trong x64dbg/Ghidra; đọc ARM64 cơ bản |
| 5 (3–4 ngày) | Android Memory | Mục 5 + Lab E | Đọc maps app lab qua run-as; ELF AArch64; JNI |
| 6 (1–2 ngày) | C# WinForms Integration | Mục 6 + Lab F | UI async + test engine; ghi chú ràng buộc AutoDock |

Thứ tự giai đoạn bám sát chỉ thị: **Process Memory → Memory Scanning → Pointer Analysis → Reverse Engineering → Android Memory → C# WinForms Integration**; Memory Management là bước đệm lý thuyết ngắn, công cụ được dùng xuyên suốt (bảng ở mục 7).

## 9. Áp dụng cho nhiệm vụ đăng nhập và nhận thưởng

### 9.1 Kết luận từ code/tài liệu hiện hành

- Cần phân biệt hai việc: quest ngày `login` (`taskId=1001`) và phần thưởng điểm danh/đăng nhập nếu game có màn riêng. Catalog hiện chỉ xác nhận task `1001`; không đủ căn cứ để coi nó là hệ thống điểm danh.
- `DailyQuestFlowCatalog` đánh dấu task `1001` hoàn tất khi login. `DailyQuestPresenceTracker` chỉ trả `Done` khi nhận snapshot **authoritative** mà task vắng mặt; task vắng trong nguồn không authoritative phải là `Unknown`, không được tự suy ra đã xong.
- `UnverifiedGameStateReader` hiện trả `Unsupported`. `OfflineGameStateReader` chỉ nhận dữ liệu mẫu/ngoại tuyến. Chưa có connector live được xác minh để đọc trạng thái task hoặc đối soát reward.
- Client map đã ghi trong `NhiemVuNgay-FlowMap.md`: task có thưởng chưa nhận dùng luồng nội bộ `DrawDailyTaskRewardRequest`. Đây là quan sát giao thức/client, không phải public API hay transport được AutoDock xác minh; AutoDock hiện không gửi request này.

### 9.2 Kiểm kê danh sách kỹ thuật theo mức áp dụng

| Nhóm trong danh sách | Dùng được cho quest login trong AutoDock hiện tại? | Nơi thực hành/giới hạn |
|---|---|---|
| Memory Management | Không trực tiếp. Chỉ là kiến thức nền, không cho biết login/reward state. | Lab tiến trình tự tạo. |
| Process Memory: `OpenProcess`, `Read/WriteProcessMemory`, `VirtualQueryEx`, handle, vùng nhớ | Không dùng với process game. | Chỉ target do mình tạo; không ghi/đọc RAM game. |
| Memory Scanning: exact/unknown/changed/increased/decreased, pointer scan/chain, filtering | Không dùng để tìm cờ login, task hay reward trong game. | Chỉ dữ liệu synthetic trong LabTarget. |
| Reverse Engineering, debugger, disassembly, object/offset/type analysis | Không attach debugger/hook hoặc suy trạng thái gameplay từ process game. | Ghidra/IDA/x64dbg/ReClass trên binary tự biên dịch; dữ liệu client tĩnh đã có không thay thế connector live. |
| Android process, root, `/proc/[pid]/maps`/`mem`, ELF/JNI/native/ARM64 | ADB discovery/transport được phép theo ranh giới dự án; root và đọc bộ nhớ package game không được dùng. | ELF/JNI và `/proc` chỉ trên APK lab tự build. |
| C# / Windows API | `Task`, `CancellationToken`, `SafeHandle` và điều phối UI có thể dùng cho connector hợp lệ sau này; API đọc/ghi process memory chỉ dùng trong lab. | Không thêm memory reader/scanner vào AutoDock. |
| Công cụ CE, x64dbg, ReClass.NET, Ghidra, IDA Free, WinDbg, ADB, Profiler, System Informer | Chỉ ADB discovery/monitoring trong phạm vi đã xác nhận; các công cụ RE/process memory không dùng lên game. | Chọn target lab tự tạo; không nâng quyền để vượt bảo vệ game. |

### 9.3 Pháp môn phù hợp để hoàn thành nhiệm vụ

1. Chỉ tự đánh dấu task `1001` sau khi có event login/snapshot từ SDK, API, IPC hoặc connector khác được nhà phát hành hỗ trợ và xác minh.
2. Chỉ lập bước nhận thưởng khi snapshot đó nói rõ task/claim chưa nhận; gửi lệnh claim chỉ khi có contract được hỗ trợ, hiểu phản hồi và có cách đọc lại để đối soát.
3. Nếu không có kênh như trên, giữ `Unsupported` hoặc yêu cầu người chơi thao tác thủ công. Không lấy emulator process đang chạy, foreground package, thời gian chờ, RAM, route nội bộ hay việc ADB online làm bằng chứng đã login/claim.
4. Nếu đại lão nói “nhận thưởng đăng nhập” là phần điểm danh riêng, cần định danh tên/màn hoặc tài liệu API chính thức của tính năng đó; model hiện tại chưa chứng minh nó thuộc task `1001`.

Đánh giá này chỉ dùng code và tài liệu đang có; không attach game, không đọc RAM, không capture traffic, không bấm hoặc gửi lệnh claim. Mọi kỹ thuật memory trong các mục trước vẫn thuộc lộ trình lab riêng.

## 10. Ràng buộc & việc chưa làm

- Tài liệu nghiên cứu/lý thuyết + thiết kế lab; lượt áp dụng cho login chỉ cập nhật đánh giá tài liệu, **không sửa source, không thêm dependency, không build/test**.
- Không có kết luận mới nào về khả năng đọc trạng thái game live: vẫn không có connector/executor đã xác minh → `Unsupported`; package 1.2.4 không debuggable, root đang tắt, các kỹ thuật trong tài liệu **không** được dùng cho quest state/gameplay.
- Nếu đại lão muốn tiến hành Lab A–F, cần chốt nơi đặt lab ngoài repo và xác nhận viết mã lab; nếu muốn thay đổi quy tắc cấm đọc RAM, cần quyết định rõ trước khi bàn bất kỳ tích hợp nào vào AutoDock.
- Tài liệu liên quan: `AGENTS.md`, `src/AutoDock/AGENTS.md`, `doc/AutoDock-HienTai/README.md`, `AI-Memory.md`, `06-GiamDungLuong-ChongDichNguoc.md`; lịch sử gần nhất trong `doc/Agent-Handoff.md` (Lượt 104–108).
