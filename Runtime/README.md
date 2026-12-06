# Contract và flags

Dev tích hợp game/SDK đọc `DebugSdk.BuildType` trước init và tự áp policy của owner. Production assembly chỉ reference `RiseOn.Debug`, không reference Tools. Ba feature Commands/Console/Performance chỉ nói capability đã compile, không nói menu mở hay SDK ready.

`DebugFlags.<Key>` là const theo compilation; kết hợp runtime state ở call site. `DebugFlagKey` có số ID ổn định. Dev thêm `DebugFlagActivator` vào object active ban đầu và chọn key; Awake gọi SetActive một lần. Flag false không strip object/code/assets của game. Component không chạy Awake trên object chưa active. Component kế thừa có protected virtual Awake.

Key rename qua settings giữ ID; xóa key đang dùng phải sửa callers/components trước Apply flags and tools. Key serialized thiếu báo object/scene, không biến thành false. Final giữ contract, flags, enum và component; không có facade mở tools no-op.

[Về README](../README.md)
