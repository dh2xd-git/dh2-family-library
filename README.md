# dh2 Family Library

> 📄 Hướng dẫn có hình: [dh2-Family-Library-Huong-dan.pdf](dh2-Family-Library-Huong-dan.pdf)

Thư viện family Revit lưu trên GitHub, gồm:

- **Web (GitHub Pages)**: tìm kiếm và lọc family, xem 3D trong trình duyệt. Với family có tham số, gõ thông số là hình 3D đổi theo ngay. Có nút tải `.rfa` và nút copy thông số sang Revit.
- **Add-in người dùng `dh2 Library`** (tab *dh2 Library*, Revit 2020 → 2027): duyệt thư viện ngay trong Revit, tải và đặt family, dán thông số từ web. Có **bộ cài .exe**, không cần build. Xem [Add-in cho người dùng](#add-in-cho-người-dùng-dh2-library).
- **Add-in quản trị `dh2 Git`** (tab *dh2 Git*): upload, ghi đè, xoá family trên web, xuất hàng loạt. Chỉ người quản lý thư viện cần.

```
 Máy bạn                         GitHub                                  Người dùng
 ─────────                       ──────                                  ──────────
 rfa\<Hãng>\*.rfa ──Revit──▶ export\<id>\meta.json/.png/.obj
                                   │ build_catalog.py
                                   ├──▶ docs\catalog.json, thumbs, models ──push──▶ GitHub Pages ──▶ trình duyệt (3D + tham số)
                                   └──▶ .rfa ──gh release upload──────────▶ Releases lib-001..  ──▶ add-in Revit (tải, preview, Place)
```

## Vì sao chia như vậy

| Nội dung | Để ở đâu | Lý do |
|---|---|---|
| File `.rfa` (nặng, nhiều) | **GitHub Releases** | Không giới hạn tổng dung lượng và băng thông, mỗi file < 2 GiB, **tối đa 1000 file / release** nên chia thành `lib-001`, `lib-002`… |
| `catalog.json`, ảnh, OBJ, `index.html` | **Repo, thư mục `docs/`** (GitHub Pages) | Trang Pages tối đa 1 GB, băng thông mềm 100 GB/tháng |
| Không dùng | Commit `.rfa` thẳng vào repo / Git LFS | Repo chặn file > 100 MiB. LFS bản miễn phí có hạn mức lưu trữ và băng thông thấp, mỗi lần tải đều bị tính |

> Với GitHub Free, Pages chỉ chạy trên **repo public**. Mọi người đều tải được các file `.rfa` trong Releases. Family của hãng (Daikin, Mitsubishi…) thường có điều khoản phân phối lại, nên kiểm tra trước khi đưa lên repo public. Nếu cần riêng tư thì dùng gói Pro/Team (Pages cho repo private) hoặc chỉ đưa family tự làm.

---

## Bước 1: Chuẩn bị

1. Tạo tài khoản GitHub, cài **Git**, **GitHub CLI** (`gh`) và **Python 3**.
2. Đăng nhập CLI: `gh auth login`.
3. Sắp xếp family trên máy theo dạng `D:\dh2-library\rfa\<Hãng>\<Thư mục Revit>\*.rfa` (xem [Tạo thư mục đúng vị trí](#bước-3b-xuất-dữ-liệu-từ-revit)). Thư mục cấp 1 sẽ thành bộ lọc **Hãng / nguồn** trên web.

## Bước 2: Tạo repo và bật web

```bash
gh repo create dh2-family-library --public --clone
# copy toàn bộ thư mục này vào repo vừa tạo
cd dh2-family-library
git add . && git commit -m "dh2 Family Library" && git push
```

Vào **Settings → Pages → Build and deployment**, chọn **Deploy from a branch**, branch `main`, thư mục `/docs`, rồi Save.
Sau 1–2 phút web chạy tại `https://dh2xd-git.github.io/dh2-family-library/`. Lúc này web đang dùng dữ liệu mẫu.

Muốn chạy thử trên máy: `cd docs && python -m http.server 8000` rồi mở `http://localhost:8000`. Mở thẳng file bằng double-click sẽ không chạy, vì trang phải đọc `catalog.json` qua web server.

## Bước 3: Cài add-in quản trị dh2 Git (Revit 2020 → 2027)

> **Không tải "Download ZIP" của repo để cài.** File zip `dh2-family-library-main` chỉ có mã nguồn, chưa có DLL, nên Revit không nhận. Dùng bộ cài dưới đây.

**Cách nhanh (khuyên dùng): bộ cài**
1. Tải **[dh2-Git-Setup.exe](https://github.com/dh2xd-git/dh2-family-library/releases/download/git-addin/dh2-Git-Setup.exe)** (link cố định, luôn là bản mới nhất; GitHub tự build mỗi khi `tools/revit` thay đổi).
2. Đóng Revit, chạy file. Windows có thể báo *Windows protected your PC*: bấm **More info → Run anyway**.
3. Chọn phiên bản Revit (máy có bản nào được chọn sẵn) → **Cài đặt**. Không cần quyền Administrator.
4. Mở Revit: tab **dh2 Git** gồm 3 nhóm: *Thư viện* (Upload family, Xoá khỏi web, Xuất hàng loạt), *Dùng family* (Apply từ web, Preview family) và *Web* (Mở thư viện, Builder trực quan).

   ![Tab dh2 Git](tools/revit/ribbon-preview.png)

File được cài vào `%AppData%\Autodesk\Revit\Addins\<năm>\dh2Git\`, mỗi năm Revit một bản riêng. Token đã lưu (`%AppData%\dh2\settings.json`) giữ nguyên khi cài lại.

**Tự build từ mã nguồn (khi sửa code)**
1. Cài **.NET 8 SDK** (thêm **.NET 10 SDK** nếu build cho Revit 2027) từ https://dotnet.microsoft.com/download.
2. Đóng Revit, double-click `tools\revit\build_and_install.bat`: script tự tìm các bản Revit có trên máy, build và cài cho từng bản. Chỉ một bản: `build_and_install.bat 2024`.

Lần build đầu cần Internet để tải gói NuGet. Nếu máy đã cài Revit đúng phiên bản, script dùng luôn `RevitAPI.dll` của máy.

**Ghép vào add-in sẵn có (ví dụ MS MEP):** thêm 4 file `.cs` vào project của bạn.
- Với Revit 2020/2021: thêm hằng `PRE2022` vào *Project → Properties → Build → Conditional compilation symbols*, vì 2 bản này dùng API đơn vị cũ.
- Thêm các tham chiếu `PresentationCore`, `PresentationFramework`, `WindowsBase`, `System.Xaml`, `System.Net.Http`, `System.Security`, `System.Drawing`, `Newtonsoft.Json`.
- Sửa `<Assembly>` trong `.addin` thành DLL của bạn.

| Revit | .NET | Hằng biên dịch |
|---|---|---|
| 2020 | Framework 4.7 | `PRE2022` |
| 2021 | Framework 4.8 | `PRE2022` |
| 2022–2024 | Framework 4.8 | — |
| 2025+ | .NET 8 (`net8.0-windows`) | — |

## Bước 3b: Xuất dữ liệu từ Revit

| File | Lệnh / lớp | Việc làm |
|---|---|---|
| `ExportLibrary.cs` | `ExportLibraryCommand` | Quét `SourceDir` và mở từng family. Xuất `meta.json` (tham số, giá trị từng type, công thức), ảnh preview `.png` và lưới `.obj` cho từng type |
| `FamilyPreviewWindow.cs` | `FamilyPreview.Show(uiapp, path)` | Cửa sổ **PreviewControl** kèm bảng tham số: sửa giá trị rồi Enter thì family regenerate và 3D cập nhật. **Place Family** tạo type mới rồi đặt vào project |
| `OnlineFamilyLoader.cs` | `OnlineFamily.Download / Place`, `ApplyFromClipboardCommand` | Tải `.rfa` từ Releases về `%LOCALAPPDATA%\dh2\FamilyCache` (giữ **tên gốc** để tên family đúng). Áp JSON copy từ web |
| `UploadToLibrary.cs` | `UploadFamilyCommand` | **Upload 1 family từ Revit lên web bằng 1 nút** (xem Bước 4b) |
| `UploadToLibrary.cs` | `RemoveFamilyCommand` | **Xoá family khỏi web**: chọn trong danh sách → xoá file .rfa trên Releases + catalog + ảnh + OBJ (1 commit) |

**Tạo thư mục đúng vị trí cho Xuất hàng loạt**

Lệnh **Xuất hàng loạt** (tab dh2 Git) đọc family từ `D:\dh2-library\rfa` và ghi kết quả vào `D:\dh2-library\export`. Máy không có ổ D thì dùng `Documents\dh2-library`. Từ dh2 Git 1.1.1, bấm lệnh khi chưa có thư mục `rfa` thì add-in **tự tạo sẵn cấu trúc mẫu**, mở thư mục ra và kèm file `HUONG-DAN.txt`.

```
D:\dh2-library\
├─ rfa\                              ← chép family vào đây
│  ├─ dh2\                           ← cấp 1: HÃNG / NGUỒN (bộ lọc Hãng trên web)
│  │  ├─ Doors\                      ← cấp 2: THƯ MỤC trên web (tên như thư viện Revit)
│  │  │  ├─ Cửa nhôm\                ← cấp 3+: thư mục con (tuỳ ý)
│  │  │  │  └─ Cửa đi 2 cánh.rfa
│  │  │  └─ Cửa gỗ 1 cánh.rfa
│  │  ├─ Casework\
│  │  └─ Generic Models\
│  └─ Xingfa\
│     └─ Windows\
│        └─ Cửa sổ mở quay.rfa
└─ export\                           ← add-in ghi kết quả (đừng sửa tay)
```

- **Cấp 1 = hãng/nguồn**: `dh2`, `Xingfa`… Thêm hãng thì tạo thư mục mới cạnh `dh2`.
- **Cấp 2 = thư mục trên web**: nên đặt đúng tên như thư viện Revit để family vào đúng chỗ trong cây thư mục: `Casework`, `Doors`, `Electrical`, `Furniture`, `Generic Models`, `Lighting`, `Mechanical`, `Plumbing`, `Railings`, `Specialty Equipment`, `Structural Columns`, `Structural Framing`, `Windows`… (đủ danh sách trong `docs/folders.json`). Tên khác (vd `Hàng rào`) vẫn được, web thêm thư mục mới.
- **Cấp 3 trở xuống**: thư mục con trên web, tuỳ ý.
- File backup của Revit (`tên.0001.rfa`) tự bỏ qua. Thư mục trống để nguyên không sao.
- Chỉ vài family thì dùng **Upload family** cho nhanh, không cần thư mục này.

Chạy lệnh trong một Revit đang mở (project nào cũng được). Muốn dùng thư mục khác: sửa `Root` trong `ExportLibrary.cs` rồi build lại.
Lệnh chạy lại được: family đã xuất mà file `.rfa` không đổi sẽ bị bỏ qua, file đã sửa thì xuất lại. Với khoảng 13.000 family, nên chạy theo đợt (mỗi đợt vài nghìn) rồi khởi động lại Revit để giải phóng bộ nhớ. Lỗi được ghi vào `export\_errors.log`.
Family host trên tường hoặc mặt (face-based) không đặt thử được ở điểm (0,0,0), nên chỉ có ảnh, không có OBJ.

## Bước 4: Đưa lên web sau khi Xuất hàng loạt

**Từ dh2 Git 1.1.3: không cần làm gì thêm.** Xuất xong, Revit hỏi **"Đưa N family lên web?"**:

1. Bấm **Đưa lên web ngay**. Add-in dùng token đã lưu (lần Upload family trước) để đưa từng family lên: file `.rfa` vào GitHub Releases, ảnh/3D/thông số vào thư viện. Revit bận khoảng 10–30 giây mỗi family.
2. Xong sẽ hiện **"Đã đưa lên web: N/N family"** và nút **Mở thư viện trên web**. Web cập nhật sau 1–2 phút.
3. Bấm **Để sau** thì lần sau bấm Xuất hàng loạt, add-in hỏi lại các family chưa đưa lên. Family đã đưa lên được đánh dấu bằng file `published.txt` trong thư mục export của nó; sửa `.rfa` rồi xuất lại thì add-in hỏi đưa bản mới lên.
4. Chưa có token đã lưu: bấm **Upload family** một lần để nhập token, rồi bấm lại Xuất hàng loạt. Lỗi (nếu có) ghi ở `export\_publish.log`.

Thư mục family trên web lấy theo đường dẫn: `rfa\<Hãng>\<Thư mục>\[con]\tên.rfa` → hãng `<Hãng>`, thư mục `<Thư mục>/[con]`. Family đã có trên web (cùng hãng + tên file) sẽ được ghi đè, link chia sẻ giữ nguyên.

**Cách cũ bằng Python** (khi nạp hàng nghìn family một lúc, nhanh hơn vì gộp commit; cần Python và GitHub CLI `gh`):

```bash
cd tools/python
python build_catalog.py --export D:/dh2-library/export --rfa D:/dh2-library/rfa --docs ../../docs --repo dh2xd-git/dh2-family-library           # chỉ tạo catalog
python build_catalog.py --export D:/dh2-library/export --rfa D:/dh2-library/rfa --docs ../../docs --repo dh2xd-git/dh2-family-library --upload  # + upload Releases
cd ../.. && git add docs && git commit -m "Cập nhật thư viện" && git push
```

- Mỗi `.rfa` được upload với tên là **id ASCII** (ví dụ `lib-003/chn-600-3fa2b1c9.rfa`). Nhờ vậy URL không hỏng vì tên tiếng Nhật hay khoảng trắng. Tên gốc vẫn được giữ trong `catalog.json`.
- Lần chạy sau chỉ upload các file mới hoặc đã sửa (so sánh sha1). Id cũ giữ nguyên release.
- **Dung lượng web**: OBJ chỉ được sinh cho family *không* có builder tham số. Nếu `docs/` tiến gần 1 GB, hãy giảm `MeshDetail` trong `ExportLibrary.cs` hoặc chỉ xuất OBJ cho type đầu tiên. Cũng có thể tách thư mục `models` sang một repo Pages thứ hai rồi đổi đường dẫn `model` trong catalog.

## Bước 4b: Upload từng family thẳng từ Revit (1 nút, không cần Python)

Dùng khi thêm hoặc sửa vài family hằng ngày. Bước 3–4 dành cho lần nạp hàng loạt ban đầu. Hai cách dùng chung một catalog: `build_catalog.py` giữ nguyên các family đã upload từ Revit.

**Làm một lần: tạo token**

1. GitHub → avatar → **Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token**.
2. *Repository access* chọn **Only select repositories** rồi chọn repo `dh2-family-library`.
3. *Permissions → Repository permissions → **Contents: Read and write***. Chỉ cần quyền này: nó đủ để upload Release, ghi file và tạo commit.
4. Đặt hạn dùng (ví dụ 1 năm), Generate, rồi copy token (dạng `github_pat_…`).
5. Build add-in, copy `Dh2FamilyLibrary.addin` vào `%AppData%\Autodesk\Revit\Addins\<năm>\`, rồi mở Revit.

**Mỗi lần upload**

| Đang ở đâu | Làm gì |
|---|---|
| **Family Editor** | **Save** family, rồi bấm **dh2 Git → Upload family** |
| **Project** | Chọn 1 family instance (hoặc chạy lệnh rồi click chọn), rồi bấm **dh2 Git → Upload family** |

Trong hộp thoại, điền **Tên hiển thị**, **Thư mục trên web** (chọn theo cây giống thư viện Revit như `Doors`, `Structural Framing/Steel`, hoặc gõ thư mục mới; dùng `/` cho thư mục con, ví dụ `Railings/Hàng rào`; add-in tự gợi ý theo category của family), **Hãng / nguồn**, **Repo** (`dh2xd-git/dh2-family-library`), **Nhánh Git (branch)** và **Token**. Ô branch luôn để `main`: đó là tên nhánh Git, không phải nhóm family. Token chỉ cần nhập lần đầu: nó được mã hoá bằng DPAPI và lưu ở `%AppData%\dh2\settings.json`, chỉ tài khoản Windows của bạn mở được. Sau đó bấm **Upload**.

Add-in sẽ tự làm:

1. Lưu bản sao `.rfa` ra thư mục tạm (không đụng file gốc), rồi xuất thông số từng type, ảnh preview và OBJ.
2. Upload `.rfa` lên Release `lib-NNN`. Nếu đã có file cùng id, file cũ bị thay bằng bản mới.
3. Đọc `docs/catalog.json` mới nhất, thêm hoặc cập nhật family, rồi ghi catalog + ảnh + OBJ vào **một commit**. Nếu có người khác vừa push cùng lúc, add-in tự đọc lại và thử lại.
4. Hiện link `https://dh2xd-git.github.io/dh2-family-library/?f=<id>`. GitHub Pages build lại trong khoảng 1–2 phút (xem tab **Actions** của repo), sau đó family có trên web.

**Ghi đè family cũ (không gõ lại tên):** ô **Ghi đè lên** ở đầu hộp thoại tự chọn family trên web có **cùng tên file .rfa**, rồi điền sẵn tên hiển thị và hãng. Bấm Upload là thay file .rfa, ảnh, hình 3D và thông số, còn link chia sẻ giữ nguyên.
- Nếu file mới đã đổi tên (ví dụ `…_v2.rfa`): bấm vào ô **Ghi đè lên**, gõ vài chữ đầu của tên family, rồi chọn family cần thay.
- Nếu muốn tạo family mới: chọn **(Family mới – không ghi đè)**.

**Quy tắc cập nhật:** cùng **Hãng** và cùng **tên file .rfa** thì cùng id, nên upload lại sẽ *ghi đè* bản cũ. Đổi hãng hoặc đổi tên file thì thành family mới. Family có tên khớp `docs/builders.json` (ví dụ `CHN_…`, `首長チャンバー…`) sẽ tự có nhãn **Tham số** và chỉnh được trên web.

**Lỗi thường gặp**

| Thông báo | Cách xử lý |
|---|---|
| Token không hợp lệ hoặc thiếu quyền | Token hết hạn, sai repo hoặc thiếu *Contents: Read and write*. Tạo token mới rồi dán vào ô Token |
| `GET …/git/ref/heads/… → 404` / "không có nhánh" | Ô **Nhánh Git (branch)** bị gõ nhầm (ví dụ tên nhóm "Hàng rào"). Sửa thành `main`, tên nhóm thì nhập vào ô **Loại**. Nếu repo còn trống thì push README lên trước. |
| Hộp thoại Revit *"Constraints are not satisfied" / "Can't make type"* khi upload | Do bước đo builder tự động thử một giá trị làm family vỡ ràng buộc. Bấm **Cancel**, upload vẫn tiếp tục. Bản add-in mới tự bỏ qua, không hiện hộp thoại. |
| Web chưa thấy family | Chờ Pages build xong (tab Actions) rồi tải lại trang |
| Family in-place / hệ thống | Không upload được. Hãy tạo family `.rfa` riêng |

> Khi upload, Revit đứng trong vài giây (gọi mạng trên luồng chính của Revit). Với file lớn hơn vài chục MB, hãy upload hàng loạt bằng Bước 4.

### Xoá family khỏi web

Bấm **dh2 Git → Xoá khỏi web**. Gõ tìm theo tên, file hoặc hãng, tick các family cần xoá, bấm **Xoá đã chọn** rồi xác nhận.

- File `.rfa` trên GitHub Releases bị xoá **vĩnh viễn**, nên hãy giữ bản gốc trên máy.
- Mục trong catalog, ảnh và OBJ bị gỡ trong một commit. Nếu xoá nhầm, có thể khôi phục từ lịch sử commit, hoặc đơn giản là upload lại family đó.
- Lệnh dùng token đã lưu khi Upload. Nếu chưa có token, chạy Upload một lần trước.

## Chia sẻ thư viện cho người khác

| Mức | Người nhận làm được gì | Bạn gửi gì | Người nhận cần |
|---|---|---|---|
| 1. Xem và tải | Tìm, xem 3D, nhập thông số, tải `.rfa` | Link web, hoặc link từng family (nút **Copy link**) | Trình duyệt. Không cần tài khoản |
| 2. Dùng trong Revit | Duyệt thư viện trong Revit, đặt family, dán thông số từ web | Link bộ cài **dh2-Library-Setup.exe** (xem dưới) | Chạy bộ cài. Không cần tài khoản hay token |
| 3. Upload / xoá | Thêm, sửa, xoá family trên web | Lời mời Collaborator | Tài khoản GitHub + token **classic** |

**Mức 1: gửi link**
- Cả thư viện: `https://dh2xd-git.github.io/dh2-family-library/`
- Một family: mở family đó rồi bấm **Copy link**. Link có dạng `…/dh2-family-library/?f=<id>`, người nhận bấm vào là mở thẳng family đó. Vào web bằng địa chỉ thường thì luôn hiện trang chủ trước.
- Người nhận bấm **Tải .rfa**, rồi trong Revit vào **Insert → Load Family**.

**Mức 2: gửi add-in người dùng**
Gửi link bộ cài: `https://github.com/dh2xd-git/dh2-family-library/releases/download/client/dh2-Library-Setup.exe` (hoặc bảo họ bấm **Tải bộ cài** ở mục *Add-in Revit* trên trang chủ). Xem chi tiết ở [Add-in cho người dùng](#add-in-cho-người-dùng-dh2-library).

**Mức 3: cho phép upload / xoá**
1. Repo → **Settings → Collaborators → Add people**, nhập username GitHub của người đó. Họ cần bấm chấp nhận trong email mời.
2. Người đó tạo **token classic** tại `https://github.com/settings/tokens/new`, tick `public_repo`. Token *fine-grained* **không dùng được** để ghi vào repo của tài khoản khác.
3. Người đó cài add-in quản trị bằng **dh2-Git-Setup.exe** (Bước 3). Trong hộp thoại Upload, giữ Repo là `dh2xd-git/dh2-family-library` và dán token **của họ**.
4. Collaborator có toàn quyền ghi, kể cả xoá family. Muốn gỡ quyền: **Settings → Collaborators → Remove**. Nếu nhóm lớn, nên chuyển repo sang một **Organization** (miễn phí) để phân quyền theo nhóm.

> Repo đang ở chế độ public, nên ai có link cũng xem và tải được. Đừng đưa lên family có bản quyền hoặc thông tin nội bộ.

## Add-in cho người dùng: dh2 Library

Add-in riêng cho **người dùng thư viện**: chỉ xem và lấy family về Revit, không có upload hay xoá. Không cần tài khoản GitHub hay token. Mã nguồn ở `tools/client/`.

**Cài đặt (người dùng)**
1. Tải **[dh2-Library-Setup.exe](https://github.com/dh2xd-git/dh2-family-library/releases/download/client/dh2-Library-Setup.exe)** (link cố định, luôn là bản mới nhất).
2. Chạy file (**không cần tắt Revit**). Windows có thể báo *Windows protected your PC* vì bộ cài chưa ký số: bấm **More info → Run anyway**.
3. Chọn phiên bản Revit (2020 → 2027; máy có bản nào sẽ được chọn sẵn) → **Cài đặt**. Cài cho người dùng hiện tại, không cần quyền Administrator.
4. Nếu Revit đang mở: Revit hiện thông báo *Đã cài dh2 Library* → bấm **Nạp lại ngay (Reload)** là dùng luôn. Lỡ bấm *Để sau* thì bản mới tự nạp khi bấm một nút trên tab dh2 Library. Riêng **lần cài đầu tiên** (hoặc nâng từ bản 1.0.x) cần mở lại Revit một lần, vì Revit chỉ nhận add-in mới lúc khởi động. Nếu Revit hỏi về add-in chưa ký số, chọn **Always Load**.
5. Gỡ: **Settings → Apps → dh2 Library (Revit add-in)**. Cài tay (không dùng .exe): tải `dh2-Library-addin-files.zip` cùng trang, chép thư mục năm tương ứng vào `%AppData%\Autodesk\Revit\Addins\`.

**Tab dh2 Library**

| Nút | Làm gì |
|---|---|
| **Thư viện** | Cửa sổ duyệt thư viện: cây thư mục, tìm kiếm (gõ không dấu được), ảnh, chọn type. **Đặt vào dự án** (hoặc nhấp đúp / Enter), **Chỉnh thông số rồi đặt…** (xem hình thật, sửa thông số, đặt tên type mới), **Chỉ load vào dự án**, **Xem trên web**. Duyệt được cả khi chưa mở dự án. |
| **Dán từ web** | Trên web chỉnh thông số → **Copy thông số cho Revit** → bấm nút này: tạo type mới đúng thông số, xem hình thật rồi đặt. |
| **Mở web** | Mở thư viện trên trình duyệt. |
| **Cài đặt** | Địa chỉ thư viện (mặc định thư viện dh2), dung lượng và nút xoá file đã tải, phiên bản, nút **Tải bản mới nhất**. |

- **Vì sao cập nhật không cần tắt Revit**: Revit chỉ nạp file nhỏ `dh2Library\Dh2.LibraryLoader.dll` (loader). Loader đọc phần chính `dh2Library\core\Dh2.LibraryClient.dll` vào bộ nhớ nên file không bị khoá, bộ cài ghi đè được; loader thấy file mới thì hỏi nạp lại. Mã ở `tools/client/loader/`.
- File `.rfa` tải về một lần, lưu ở `%LocalAppData%\dh2\Library`, lần sau dùng lại ngay; chỉ tải lại khi thư viện có bản mới (so mã sha1). Mất mạng vẫn duyệt được bằng danh sách đã lưu.
- Family lưu bằng Revit 2020 nên mở được trên mọi bản Revit mới hơn.

**Cập nhật add-in (người quản lý)**
- Sửa mã trong `tools/client/`, tăng `<Version>` trong `Dh2.LibraryClient.csproj`, push lên `main`. **GitHub Actions** (workflow *dh2 Library add-in*) tự build cho Revit 2020 → 2027, đóng gói bộ cài bằng Inno Setup và thay file trong Release **client**. Link tải không đổi.
- Muốn build trên máy: cài .NET 8 SDK, .NET 10 SDK (cho Revit 2027) và Inno Setup 6, rồi chạy `tools\client\build_installer.bat`. Kết quả ở `tools\client\installer\output\`.

## Chế độ quản trị: ẩn Builder, ẩn tham số, chỉ hiện hình

Người xem bình thường **không thấy** nút *Builder trực quan* và *Tạo / Sửa builder*. Muốn bật chế độ quản trị (chỉ cần một lần trên mỗi trình duyệt), mở:

`https://dh2xd-git.github.io/dh2-family-library/?admin=1`

Góc trên hiện nhãn vàng **Quản trị ✕**, bấm vào để thoát (hoặc mở `?admin=0`). Ở chế độ quản trị, khi mở một family:

- Mỗi ô thông số có nút **👁**. Bấm để **ẩn ô đó với người xem**. Tham số vẫn dùng để dựng hình, ô bị ẩn hiện mờ với dấu ◌.
- Tick **Chỉ hiện hình**: người xem chỉ thấy hình 3D và hình chiếu 2D, không có bảng thông số.
- **Quản lý mục "Phân loại theo thư mục" ở trang chủ**: bấm **Quản lý mục phân loại** (dưới tiêu đề mục). Mỗi dòng chọn **icon**, **tên hiển thị**, **thư mục** (cả thư mục con, vd `Doors/Cửa nhôm`), sắp thứ tự bằng ↑ ↓, ✕ để bỏ. **+ Thêm mọi thư mục có family** để nạp nhanh, **Tự động** để quay về danh sách tự chọn, tick **Ẩn mục chưa có family**. Bấm **Áp dụng và lưu lên GitHub** (lưu vào `docs/builders.json` mục `cats`). Xoá hết mục rồi lưu = trở về tự động.
- **Đổi Family nổi bật ở trang chủ**: mở family muốn đưa lên, bấm **☆ Nổi bật** (thành ★). Tối đa 3; muốn đổi thì mở family đang ★ và bấm lại để bỏ. Nút **Ảnh lớn** chọn family cho ảnh lớn ở khung giới thiệu. Xong bấm **Lưu hiển thị lên GitHub** (lưu vào `docs/builders.json` mục `featured` và `hero`). Chưa ghim đủ 3 thì phần còn lại tự lấy family mới upload nhất.
- Bấm **Lưu hiển thị lên GitHub** (dùng token của add-in). Cài đặt được ghi vào mục `display` của `docs/builders.json`, người xem thấy thay đổi sau 1–2 phút.
- Với builder trực quan, có thể ẩn tham số ngay trong trang Builder (ô **Trên web → Ẩn (chỉ dùng cho hình)**). Cách này áp cho mọi family dùng builder đó.

Người xem cũng có nút **Thông số** (cạnh nút 2D) để tự thu gọn bảng thông số cho hình to hơn.

## Cây thư mục bên trái thư viện

Cột trái web là **cây thư mục giống thư viện Revit** (US Metric): Annotations, Cable Tray, Casework, Columns, Doors, Duct… tới Windows. *Structural Columns* và *Structural Framing* có sẵn thư mục con Concrete, Light Gauge Steel, Precast Concrete, Steel, Wood.

- Bấm thư mục để lọc, bấm ▶ / ▼ để mở hoặc thu gọn. Dòng đường dẫn trên danh sách (ví dụ *Tất cả › Structural Columns › Concrete*) bấm được để quay lại cấp trên.
- Thư mục chưa có family hiện mờ. Tick **Ẩn trống** để chỉ hiện thư mục có family.
- Sửa cây trong `docs/folders.json`:
  - `tree`: danh sách thư mục, dùng `/` cho thư mục con.
  - `map`: xếp family vào thư mục theo category Revit khi chưa chọn thư mục lúc upload, ví dụ *Air Terminals → Mechanical*.
- Family có thư mục không nằm trong danh sách vẫn hiện, vì web tự thêm nhánh đó vào cây.
- Nạp hàng loạt: thư mục con trong `rfa\<Hãng>\<thư mục>\…` trở thành thư mục trên web.

## Bước 4d: Upload đối tượng hệ thống từ project (lan can, vách kính, cầu thang, ống…)

Đối tượng hệ thống không có file `.rfa`, nên dùng nút riêng **Upload đối tượng** (tab dh2 Git, nhóm Thư viện):

1. Mở project, chọn các đối tượng cần đưa lên (một hoặc nhiều: lan can, vách kính, cầu thang kèm lan can, đoạn ống gió, ống thoát nước, tường…). Chưa chọn thì bấm nút xong chọn rồi bấm **Finish**.
2. **Upload đối tượng** → hộp thoại như Upload family: tên hiển thị, thư mục trên web, hãng, ghi đè.
3. Add-in chép các đối tượng (kèm type của chúng) sang một file `.rvt` nhỏ, dời tâm về gốc toạ độ, xuất hình 3D + ảnh, rồi đưa lên web. Trên web hiện nhãn **Đối tượng hệ thống (.rvt)**, nút tải là **Tải .rvt**.

Người dùng đặt vào project: add-in **dh2 Library** (1.2.0 trở lên) → **Thư viện** → chọn mục → **Đặt vào dự án (chọn điểm)** → click điểm đặt trên **mặt bằng**. Đối tượng được chép vào, level khớp theo thứ tự cao độ bắt đầu từ level của mặt bằng đang mở (cầu thang 2 tầng sẽ nối level hiện tại với level ngay trên). Type trùng tên trong project thì dùng type có sẵn.

- Không đặt được trong view 3D (không có mặt phẳng làm việc): mở một Floor Plan.
- Family thường (cửa, thiết bị…) vẫn dùng **Upload family** để có thông số và builder.

## Bước 4c: Upload thẳng trên web (không cần Revit)

Trang **[upload.html](https://dh2xd-git.github.io/dh2-family-library/upload.html)**, mở từ nút **Upload family** trên thanh trên cùng ở chế độ quản trị (`?admin=1`).

1. **Kết nối GitHub**: dán token (cùng token với add-in dh2 Git, quyền *Contents: Read and write*), bấm **Kiểm tra**. Tick *Nhớ trên máy này* nếu là máy của bạn.
2. **Chọn file .rfa**: kéo thả hoặc bấm để chọn, được nhiều file một lúc, mỗi file tối đa 70 MB.
3. Trang tự đọc từ file: **ảnh preview** (tự bỏ nền trắng), **phiên bản Revit**, **loại (category)** để gợi ý thư mục, và **các type kèm kích thước**. Sửa **Tên hiển thị**, **Hãng / nguồn**, **Thư mục trên web** (gõ `Doors/Cửa nhôm` để vào thư mục con). Muốn ảnh đẹp hơn thì bấm **Đổi ảnh…**.
4. Bấm **Upload N family**: tất cả vào 1 commit, thư viện cập nhật sau 1–2 phút.

Giới hạn so với upload từ Revit:

| | Upload trên web | Upload từ Revit (dh2 Git) |
|---|---|---|
| Ảnh | Ảnh preview trong file (128 px) hoặc ảnh tự chọn | Ảnh preview từng type |
| 3D, hình chiếu 2D | Không | Có |
| Thông số | Chỉ xem (đọc từ file) | Chỉnh được, builder tự động |
| Đặt vào Revit | Được (Tải .rfa, add-in dh2 Library) | Được, kèm Dán từ web |

- File .rfa upload từ web nằm trong repo ở `rfa-web/<mã>/<tên file>.rfa` (không phải Release), tải qua `raw.githubusercontent.com`.
- **Nâng cấp lên 3D**: upload lại family đó từ Revit (dh2 Git → Upload family) với **cùng tên file và hãng**: mã family trùng nên tự ghi đè, add-in chuyển file sang Release và xoá bản trong repo.
- Upload trên web một family đã có từ Revit: trang cảnh báo, phải tick *Vẫn ghi đè* (sẽ mất 3D và builder).
- Xoá family upload từ web: mục **Family đã upload từ web** cuối trang upload, hoặc add-in dh2 Git → Xoá khỏi web.
- Repo GitHub nên dưới vài GB: family nặng hoặc rất nhiều family thì upload từ Revit (file lên Release, không làm nặng repo).

## Bước 5: Viết builder để chỉnh tham số trên web

Trình duyệt không đọc được hình học bên trong `.rfa`. Muốn gõ thông số trên web mà hình 3D đổi theo, ta viết lại "công thức dựng hình" của family bằng JavaScript, gọi là **builder**. Mỗi builder dùng được cho **mọi family cùng dạng** (cùng logic hình học, khác kích thước).

```
 family .rfa ── upload ──▶ catalog.json: type.v = { "Width": 3000, "Goc quay": 60, … }   (tên tham số Revit)
                                   │
 docs/builders.json:  match tên file ─▶ builder "door_bifold" + map { "W": "Width", "ANGLE": "Goc quay", … }
                                   │
 docs/index.html:  BUILDERS.door_bifold.build(v, k)  ──▶  hình 3D, cập nhật mỗi lần gõ
```

Web áp quy tắc ngay khi tải trang, nên family **đã upload không cần upload lại**. Có sẵn ví dụ thật: **Cửa đi 4 cánh – Trượt gập** (`door_bifold`).

### Builder tự động (add-in tự làm khi upload, không phải thao tác gì)

Khi bạn **Upload family** (hoặc **Xuất hàng loạt**), add-in tự đo ảnh hưởng của từng tham số kích thước lên hình học, rồi lưu kết quả vào `docs/models/…/morph.json`. Cách đo:
- Lần lượt tăng và giảm từng tham số **độ dài / góc không có công thức** trong family, regenerate, rồi so sánh lưới tam giác. Không có gì được lưu vào file `.rfa`.
- Từ đó web dựng lại hình 3D cho **giá trị bất kỳ** bạn nhập, dùng đúng tên tham số Revit. Nút **Copy thông số cho Revit** gửi sang Revit đúng các tên đó.

Lưu ý:
- **Chính xác** với kích thước và vị trí tuyến tính, tức phần lớn family MEP và kiến trúc.
- **Góc quay** chỉ gần đúng (có dấu ≈) và bị giới hạn ±15°.
- Tham số làm **đổi số lượng phần tử** (mảng, ẩn/hiện) bị bỏ qua. Type khác cấu trúc với type gốc thì hiện hình cố định.
- Family đã có builder trực quan hoặc builder code thì dùng builder đó (được ưu tiên).
- Tuỳ chỉnh trong `MorphExporter.cs`: `Enabled` bật/tắt, `MaxParams = 40`, `MaxVertices = 60000`. Mỗi tham số cần 2 lần regenerate, nên family nhiều tham số upload lâu hơn vài chục giây.
- Family upload **trước** bản add-in này cần upload lại (ô "Ghi đè lên" tự chọn) để có builder tự động.

### 5.0 Builder trực quan (khuyên dùng, không cần code)

Mở `https://dh2xd-git.github.io/dh2-family-library/builder.html`, hoặc trên thư viện mở family rồi bấm **Tạo builder** / **Sửa builder**.

1. **Family để thử** (thanh trên): chọn family. Hình gốc của family hiện **mờ màu xanh** trong khung 3D để làm mẫu (tắt bằng ô **Hình family gốc**). Bấm **Lấy tham số từ family** để tạo sẵn ô nhập cho mọi tham số số và Yes/No của family. Xoá bớt các tham số không ảnh hưởng hình.
2. **Tab 2 · Hình khối**: bấm **+ Hộp bao family** để tạo sẵn khối đúng kích thước bao, hoặc **+ Hộp / + Trụ / + Nón**. Dựng các khối khớp với hình mờ. Bấm một khối để chọn: khối tô **vàng** trong 3D, kéo các mũi tên để di chuyển (bước kéo chọn ở góc dưới).
3. Mỗi ô (vị trí, kích thước, xoay) nhận **số mm** hoặc **công thức** theo mã tham số, ví dụ `W/2 - FRAME/2`. Bấm các mã hiện sẵn để chèn vào ô đang gõ. Ô viền đỏ là công thức sai, rê chuột vào để xem lý do.
4. **Lặp** (ví dụ `N/2`) để nhân bản khối, dùng `i` = 0, 1, 2… trong công thức. **Hiện khi** để bật/tắt khối theo tham số Yes/No hoặc điều kiện như `W > 1000`.
5. Ô **Thử thông số** ở dưới hình 3D: gõ thử giá trị để kiểm tra hình đổi đúng (không lưu).
6. **Lưu lên GitHub**: dán token (cùng token của add-in). Thư viện cập nhật sau 1–2 phút, áp cho mọi family khớp mục "Áp dụng cho file .rfa có tên chứa".

Có sẵn ví dụ: builder **Cửa đi xếp trượt gập** (`cua-truot-gap`) cho family cửa Xingfa. Builder trực quan lưu trong mục `"visual"` của `docs/builders.json`. Các mục 5.1–5.4 dưới đây là cách viết builder **bằng code** cho hình phức tạp.

### 5.1 Xem tên tham số của family
Mở family trên web: các family chưa có builder hiện bảng *Thông số type (chỉ đọc)* với đúng tên tham số Revit. Hoặc trong Revit mở **Family Types**. Chọn những tham số **ảnh hưởng hình dạng**: kích thước, góc, số lượng, bật/tắt.

### 5.2 Viết builder trong `docs/index.html` (mục `BUILDERS`)

```js
door_bifold: {
  title: 'Cửa xếp trượt gập',
  params: [                                   // mỗi dòng = 1 ô nhập trên web
    N('W', 3000, 'Lỗ cửa', {label: 'Width', min: 600, max: 8000}),          // N = số (mm)
    N('ANGLE', 60, 'Cánh', {label: 'Goc quay', min: 0, max: 90, unit: '°'}),
    N('N', 4, 'Cánh', {label: 'Số cánh (chẵn)', min: 2, max: 12, step: 2, unit: ''}),
    // Bo('KEY', true, 'Nhóm', {label: '…'})  = ô tick (Yes/No)
    // Tx('KEY', 'chữ', 'Nhóm', {label: '…'}) = chữ, không ảnh hưởng hình
  ],
  build(v, k) {                               // v = giá trị hiện tại, k = bộ dựng hình
    k.box(-v.W / 2 + 25, 0, v.H / 2, 50, 100, v.H, 'dark');   // khuôn trái
    // … xem code đầy đủ trong index.html
  },
  label: v => `${v.W}x${v.H}-${v.ANGLE}deg`   // hậu tố tên type khi Copy sang Revit
}
```

| Lệnh dựng | Ý nghĩa |
|---|---|
| `k.box(x, y, z, dx, dy, dz, màu?, [rx, ry, rz]?)` | Khối hộp, **tâm** tại (x, y, z), kích thước dx × dy × dz (mm), xoay tuỳ chọn (radian) |
| `k.cyl(x, y, z, r, dài, trục, màu?, rTrên?)` | Trụ hoặc nón, tâm (x, y, z), bán kính r. Trục `'x'`, `'y'` hoặc `'z'`. Có `rTrên` thì thành hình nón cụt |
| Màu | `'body'` (xám), `'dark'` (xám đậm), `'grille'` (trắng), `'conn'` (xanh, đầu nối) |
| Toạ độ | Giống Revit: **X** dọc, **Y** ngang, **Z** lên trên, đơn vị mm. `R` = đổi độ sang radian (`v.ANGLE * R`) |

### 5.3 Nối builder với family trong `docs/builders.json`

Ví dụ dưới đây chỉ để minh hoạ cách nối builder viết bằng code vào mục `"rules"`. Family cửa Xingfa hiện dùng builder trực quan `cua-truot-gap`, vì builder trực quan được ưu tiên.

```json
{ "match": "CuaDi4CanhTruotGap|Truot ?gap",
  "builder": "door_bifold",
  "map": { "W": "Width", "H": "Height", "LEAF_W": "Rong canh", "LEAF_H": "Cao canh",
           "GAP": "Canh cach san", "ANGLE": "Goc quay" } }
```

- `match`: mẫu tìm trong **tên file .rfa**, không phân biệt hoa thường, `|` nghĩa là "hoặc".
- `map`: **khoá trong builder → tên tham số trong family Revit**. Khoá nào không có trong map thì dùng giá trị mặc định của builder (ví dụ `FRAME`, `THK`, `N`).
- Nút **Copy thông số cho Revit** dùng map theo chiều ngược lại, nên Revit nhận đúng tên `Width`, `Goc quay`… Tham số do công thức điều khiển thì add-in tự bỏ qua.

### 5.4 Sửa và kiểm tra

- **Sửa ngay trên GitHub:** mở file trong repo → bấm biểu tượng bút chì (*Edit*) → sửa → **Commit changes**. Web cập nhật sau 1–2 phút.
- **Thử trên máy trước:** `cd docs` → `python -m http.server 8000` → mở `http://localhost:8000`. Nếu hình không hiện, bấm F12 và xem tab **Console**: lỗi JavaScript hiện ở đó.
- Builder chỉ là **hình đơn giản hoá** để xem nhanh. Hình chuẩn xem trong cửa sổ PreviewControl của Revit.

## Bước 6: Từ web vào Revit

1. Trên web, chỉnh thông số rồi bấm **Copy thông số cho Revit**. Clipboard sẽ chứa JSON gồm `family`, `url`, `baseType`, `newType` và `params`.
2. Trong Revit chạy lệnh **ApplyFromClipboard**. Lệnh sẽ tải family, tạo type `newType` với các thông số đó, rồi mở **cửa sổ PreviewControl** để bạn thấy hình học Revit thật trước khi bấm **Place Family**.
3. Trong Online Family Browser hiện có, gắn nút **View 3D** vào `FamilyPreview.Show(uiapp, OnlineFamily.Download(url, file))` và nút **Place Family** vào `OnlineFamily.Place(uiapp, url, file)`. URL lấy bằng `release_base + asset` trong `catalog.json` (đọc trực tiếp từ GitHub Pages).

Các lưu ý với `PreviewControl`:

- Gọi trong ngữ cảnh API: trong `IExternalCommand.Execute` với cửa sổ modal (`ShowDialog`). Nếu dùng cửa sổ modeless thì phải đi qua `ExternalEvent`.
- Luôn `Dispose()` PreviewControl **trước** `famDoc.Close(false)`. Code mẫu đã làm việc này trong `finally`, để tránh crash khi đóng cửa sổ.
- Tham số do công thức điều khiển được hiển thị xám (chỉ đọc). Giá trị của chúng tự cập nhật sau mỗi lần regenerate.

## Hướng nâng cao

- **Chỉnh tham số bất kỳ family trên web mà không cần viết builder**: cần một Revit chạy trên cloud, ví dụ Autodesk Platform Services – Design Automation for Revit (trả phí theo lượt xử lý). Luồng xử lý: nhận tham số, regenerate, xuất glTF, rồi web hiển thị. Độ trễ vài chục giây mỗi lần đổi, nên phù hợp với nút "Tạo bản xem trước" hơn là cập nhật tức thì khi gõ.
- **OBJ quá nặng**: có thể chuyển sang `.glb` nén Draco bằng `gltf-pipeline`, rồi đổi loader trên web sang `GLTFLoader`.
