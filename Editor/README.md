# Authoring và build requests

Dev dùng Project Settings > RiseOn > Debug theo thứ tự: lỗi/status/Apply flags and tools/Revert authoring edits, Editor Play, flags, Menu builder, Tools, Overlay. Mở trang chỉ đọc; Create Debug settings hoặc Apply flags and tools là thao tác ghi explicit. Dev giữ authoring tại Assets/RiseOn/Debug/Editor/Resources để loại khỏi Player, compiler input tại Assets/RiseOn/Debug/Generated. Dev chọn Apply flags and tools hoặc Discard authoring edits khi rời trang còn thay đổi. Settings/project layout và compiler input chung nằm trong Assets và được commit; Play selection nằm UserSettings, input local có .gitignore.

Dev dừng Play, đổi Play type và chờ compile. Native/custom Player request không đọc selection đó. Adapter khóa type/target/config/options, thêm extra defines cho đúng request rồi gọi BuildPipeline một lần; không đổi PlayerSettings/BuildProfile. Final không inject host; non-Final inject vào scene build đầu, host sống qua scene. AssetBundle/content-only không inject.

Trong Menu builder, catalog trái chỉ để tìm/drag; preview bên phải dùng cùng renderer. Dev tạo tab/group/row, đổi tên bằng field delayed, dùng grip/arrow để sắp thứ tự, kéo element vào row/cell để ghép/order. Drop lên cell đặt phần tử trước cell đích ở cả hai chiều. Kéo về Others chỉ bỏ placement. Xóa tab/group/row có nội dung cần xác nhận danh sách con và elements trở về Others; Cancel giữ asset, xác nhận ghi một Undo. Mỗi element có một placement; Others tự xếp category/label/key và ở cuối menu. Preview có viewport/orientation/safe insets; kiểm Play và thiết bị để đánh giá input/keyboard thật.

Dev thêm flags bằng nút thêm trên thanh Debug flags, sửa từng row và dùng nút xóa để xóa. Xác nhận xóa liệt kê component/code usages; Apply flags and tools chặn khi usages của flag đã xóa còn tồn tại.

Dev xử lý orphan theo key cũ, chọn declaration mới rồi Reattach hoặc Remove; Undo giữ thay đổi layout. Preview renames của flags tách khỏi reattach layout. Refactor chỉ sửa code trong preview còn hợp lệ; Apply flags and tools không tự sửa code. Revert authoring edits không hoàn tác code đã refactor.

Validator chỉ kiểm cấu hình/argument/symbols/assets/cây/usage của Debug. Owner SDK tự kiểm cài đặt SDK, game tự quyết recipe và pipeline phân phối. Debug không ghi CI stamp, không scan payload Final và không quản signing/upload.

[Về README](../README.md)
