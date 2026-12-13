# AhBi_WimToolkit v1.20.0 — WIM/ESD 이미지 분할 및 통합 관리 도구

Windows 설치 이미지(`.wim`, `.esd`, `.swm`, `.iso`)와 로컬 폴더를 GUI 환경에서 손쉽게 **분할 · 병합 · 변환 · 에디션 추출 · 캡처 · 최적화 · 무결성 검증**할 수 있는 통합 유틸리티입니다.

Windows 기본 `dism.exe`를 사용하며, 폴더 캡처는 번들된 `wimlib-imagex`의 압축 스레드 수를 감지된 논리 CPU 기반으로 자동 설정하거나 1–256 범위에서 수동 지정할 수 있습니다. 실제 적용 수를 표시하며, DISM에는 앱의 스레드 설정을 전달하지 않습니다. FAT32 USB 부팅 디스크 제작 시 4GB 파일 크기 제한 문제도 원스톱으로 해결할 수 있습니다.
폴더 캡처는 새 WIM Index의 이름과 선택 설명을 편집할 수 있고, 캡처 후 실제 Index 메타데이터를 조회해 로그와 작업 기록에 남깁니다.

이 프로그램은 **Windows 전용**입니다. C# WinForms/.NET Framework, DISM 및 Windows 배포 도구에 의존하므로 Android APK와 iOS 앱으로 패키징하지 않습니다.

> 최신 변경 내역은 [patch_notes.md](./patch_notes.md)에서 확인할 수 있습니다.

---

## 주요 기능

1. **WIM/ESD 이미지 분할 & 원스톱 부팅 USB 제작**
   - `.iso` 파일 드롭 시 자동 마운트(UIPI 우회 `WM_DROPFILES` 지원) 후 `sources\install.wim` 또는 `install.esd` 자동 로드
   - **원스톱 부팅 USB 제작**: ISO 부팅 파일 복사 ➔ `install.wim` 또는 `install.esd`(자동 WIM 변환) 분할 ➔ SHA-256 생성 및 자동 검증 일괄 실행
   - 파일 선택 시 비동기 **에디션 요약 한 줄 미리보기** 및 `WIM 정보 보기`에서 **Index 선택 추출·삭제(`/Delete-Image`) 연동**
   - **USB 로컬 스테이징** 및 **분할 직후 자동 무결성 검증(`Auto-Verify`)** 옵션 지원
   - **USB 설치 보조**: `ei.cfg` 생성, `autounattend.xml` 복사 및 **간편 `autounattend.xml` 생성기(한국어/OOBE/선택형 Windows 11 LabConfig)**, ISO 설치 파일 일괄 복사

2. **SWM ➔ WIM 이미지 병합 & 스크립트 내보내기**
   - 분할된 `.swm` 파일(예: `install.swm`, `install1.swm`)을 단일 `.wim` 파일로 병합
   - `.swm` 파일 드래그 앤 드롭 시 병합 탭 자동 전환
   - Windows **보내기(SendTo)** 바로가기 등록/해제, 현재 작업 **배치(`.bat`) 스크립트 내보내기** 및 **두 WIM/ESD 이미지 비교기** 지원

3. **포맷 변환, 에디션 추출 & 이미지 유지보수**
   - `WIM ➔ ESD` 고압축 변환 / `ESD ➔ WIM` 편집용 변환 / 조회한 `Index n — Name` 또는 명시적 `all` 추출
   - 변환/추출 및 마운트는 현재 원본에서 조회한 Index/이름을 사용자가 선택해야 하며, 원본 경로 변경이나 조회 실패 후에는 실행할 수 없습니다.
   - **WIM 다이어트**: 실행 전 원본 크기, Index 수/이름, 최대 압축 모드의 읽기 전용 미리보기를 표시합니다. 메타데이터만으로 출력 크기/절감량을 신뢰성 있게 예측할 수 없음을 안내하고, 실제 최적화는 DISM에서 조회한 각 숫자 Index를 순차적으로 같은 임시 WIM에 재내보내기해 전체 성공 후에만 기존 출력을 교체합니다.
   - **DISM 마운트 정리**: `/Get-MountedWimInfo` 조회 및 `/Cleanup-Wim` 잔여물 정리
   - **다중 이미지 일괄 처리 대기열(Batch Queue)** 및 시스템 트레이 최소화·완료 알림(`NotifyIcon`) 지원

4. **폴더 ➔ WIM 캡처, 이미지 적용 & 마운트/배포 도구**
   - 로컬 폴더를 `DISM` 또는 `wimlib-imagex`로 캡처하고, wimlib 선택 시 감지된 논리 CPU 수로 압축 스레드를 자동 설정하거나 수동 지정(1–256)해 CPU 사용량과 캡처 처리량을 조절. 자동 모드는 256 스레드 상한을 적용하며 감지 실패 시 1 스레드 fallback을 표시합니다.
   - 캡처 탭에서 Windows/Storage 볼륨을 읽기 전용으로 검색해 OS 설치 표식과 현재/오프라인/불명확 상태, 볼륨 레이블 및 디스크·파티션 식별 정보를 보여줍니다. 선택 가능한 원본은 사용자가 직접 선택한 경우에만 캡처 경로에 반영하며, 수동 폴더 찾아보기는 유지됩니다. 이동식/네트워크/EFI/복구/오프라인/불명확한 항목과 Storage 조회 실패는 사유와 함께 차단합니다. 현재 실행 중인 Windows 볼륨은 별도 위험 확인 후에만 캡처할 수 있으며, 출력 위치는 직접 지정해야 합니다.
   - `max`/`fast`/`none` 압축, 기존 WIM 추가 캡처, 무결성 검사, 캡처 후 검증, 제외 설정 지원
   - 스레드 설정은 wimlib 압축 작업에만 적용되며 실제 사용 스레드 수는 입력 데이터와 작업량에 따라 더 적을 수 있습니다. DISM 자체가 작업 스레드를 관리하며 앱은 개수를 설정하지 않습니다. GUI의 엔진 선택은 [캡처 시작]에 적용되고 WinPE 배치 키트는 기존처럼 DISM을 사용합니다. 포터블 패키지는 앱 옆에 전체 wimlib 실행 파일·DLL·라이선스·소스를 포함하며, 선택한 엔진이 없으면 다른 엔진으로 자동 전환하지 않습니다.
   - OS 캡처용 `/CheckIntegrity`, `/Verify`, `/Bootable`, **사용자 정의 `wimscript.ini` 편집기**, **원클릭 캡처 프리셋** 및 **WIM 적용(`/Apply-Image`, DISM에서 확인한 이미지 Index/에디션·설명·Windows 버전·아키텍처 표시, `/Compact`, `autounattend.xml` 바로 적용, `bcdboot`·부트 파티션 자동 매칭/수동 선택·UEFI/BIOS 파티션 도우미)** 지원
   - Apply 창에서 Windows 대상과 부팅 파일 대상을 별도 파티션 목록으로 선택합니다. 로컬 드라이브 문자·볼륨 레이블·디스크/파티션·파일시스템·크기·UEFI ESP/MBR Active 정보를 표시하며 실패한 조회, 변경된(stale) 선택, 비로컬/불일치 경로는 차단합니다. 기본 경로는 실행 중인 Windows 볼륨을 제외한 NTFS 파티션 루트이며, 사용자 지정 하위 경로·시스템 디스크·현재 Windows 볼륨은 실제 경로와 위험을 확인합니다.
   - 파티션 목록은 UEFI ESP를 파란색, BIOS/MBR Active를 주황색, 일반/비호환 항목을 회색으로 구분하고 선택 항목은 테마에 맞는 테두리와 배경으로 강조합니다. 색상 범례와 조회 실패·빈 목록 경고는 한국어/English 및 밝은/어두운 테마에 맞춰 표시됩니다.
   - 부팅 대상(별도) 드롭다운과 바로 아래 범례·요약·안내 문구는 줄바꿈 가능한 높이로 재배치되며, 창 크기에 따라 아래 옵션 영역과 스크롤 범위도 함께 조정됩니다.
   - 고급 autounattend.xml 편집기의 제품 키 설명 행은 충분한 폭과 높이를 사용하고 비밀값 안내와 겹치지 않도록 배치해 바로 아래 드라이버 경로 입력이 잘리지 않게 합니다.
   - 적용 대화상자는 화면 작업 영역에 맞춰 크기를 조정하고, 시스템 파티션 설정을 적용 대상 바로 아래에 배치합니다. Index 조회 실패 시 종료 코드와 stdout/stderr를 표시하며, 실패/빈 목록/원본 변경 상태에서는 적용할 수 없습니다.
   - WIM Apply에서 선택한 Windows 데이터 파티션을 포맷하는 옵션은 기본 해제이며, NTFS를 명시적으로 선택하고 디스크/파티션/볼륨 및 데이터 영구 삭제를 재확인해야 합니다. 포맷 직전 대상을 다시 검증하고, EFI System·MBR Active·현재 Windows 볼륨·현재 시스템/부팅 디스크·불명확한 파티션/파일시스템은 차단합니다. 별도 부팅 파티션은 포맷하지 않으며, 포맷 실패 시 Apply를 중단하고 포맷 후 Apply 실패 시 데이터가 이미 삭제된 상태임을 알립니다.
   - WIM Apply에서 파티션 초기화 도우미로 이동하면 모달 Apply 창을 먼저 닫고 메인 탭으로 전환합니다. 초기화 완료·취소·실패 후 돌아가기 버튼으로 Apply를 다시 열며, 파티션 인벤토리를 새로 조회하고 Windows/별도 부팅 대상을 다시 선택해야 합니다. 원본 파일 메타데이터와 새 Index 조회가 일치할 때에만 source/Index를 복원하며 자동 실행하지 않습니다.
   - **메인 탭 파티션 초기화 도우미**: 표준/권장 UEFI/GPT 및 표준/권장 BIOS/MBR 네 프리셋을 제공하고 디스크를 자동 선택하지 않습니다. 5개 번호 단계로 삭제 경고/디스크 선택 → 항상 표시되는 외장 디스크 허용 안내(확실한 외장 디스크에서만 활성, 기본 해제) → 프리셋/대상 번호/용량 검토 → 최종 OK/Cancel 확인 및 실행 → 결과·WIM Apply 복귀 순서를 표시합니다. DiskPart 미리보기 표시는 제거했지만 스크립트 생성·검증과 실행 직전 대상 재검증은 유지합니다. GPT 표준 ESP는 512/512e에서 Microsoft 최소 200 MB, 4Kn에서 300 MB이며 권장 ESP는 도구 권장 500 MB입니다. 별도 미포맷 MSR 16 MB와 남은 공간의 NTFS Windows 파티션을 생성합니다. MBR 표준은 Microsoft 최소 100 MB, 권장은 도구 권장 500 MB의 활성 NTFS 시스템 파티션과 별도 Windows 파티션을 생성합니다. WinRE/복구 파티션은 생성하지 않습니다. 디스크 목록에는 현재 파티션 역할을 실제 번호 순서로 `EFI+MSR+Windows`처럼 표시하며, 근거가 부족하면 `Unclassified`, 인벤토리를 읽지 못하면 `Structure unavailable`로 구분합니다. 상세에는 실제 파티션 번호와 구조 역할을 보존합니다. 인벤토리의 모든 디스크 번호(2 포함)를 보존하며 실패 항목은 차단 사유와 함께 표시합니다. 최종 확인은 정확한 디스크와 데이터 삭제 경고가 있는 OK/Cancel 모달이며 확인 문구 입력은 요구하지 않습니다.
   - 새 WIM 캡처는 임시 파일에서 완료 및 선택적 검증 후에만 최종 경로로 안전하게 교체합니다. 캡처 실패·취소 시 기존 출력은 유지되며, 출력 경로가 원본 폴더와 같거나 내부에 있으면 캡처를 차단합니다. 기존 WIM 추가 캡처 동작은 별도로 유지됩니다.
   - SWM 병합·이미지 변환/추출·최적화는 임시 출력을 성공 후 교체해 기존 파일을 보존합니다. 실패/취소 또는 작업 중 대상 변경 시 교체하지 않습니다. 분할/일괄 출력은 기존 파일을 먼저 삭제하지 않고 충돌 시 고유 이름을 사용하며, 체크섬은 정확한 분할 세트만 대상으로 합니다.
   - USB 설치 보조는 대상 드라이브 문자, 볼륨명, 이동식 종류, 파일시스템, 전체 용량 및 여유 공간을 표시합니다. 내부/고정·네트워크·현재 Windows 볼륨과 FAT32/NTFS 이외 파일시스템은 거부하고 실제 쓰기 직전에 대상과 공간을 다시 확인합니다. NTFS는 UEFI 펌웨어 호환성 확인이 필요합니다.
   - ISO USB 복사 전 `setup.exe`, `sources\boot.wim`, install WIM/ESD 및 BIOS/UEFI 부트 로더를 확인합니다. 복사 파일 수·필요 공간을 계산하고 FAT32의 단일 파일 4 GiB 제한을 검사합니다. 같은 경로의 기존 파일 개수/이름을 먼저 보여 주고, 승인된 파일만 덮어씁니다. 복사 후 전체 파일 수와 필수 파일을 점검하고 복사 파일 각각의 SHA-256을 원본과 비교합니다. 다른 USB 파일은 삭제하지 않습니다. 원스톱 흐름은 이후 기존 install 이미지 분할 및 체크섬 자동 검증을 수행합니다.
   - 분할 SWM이나 배치 처리에서 기존 출력 세트는 자동 삭제하지 않습니다.
   - WIM/ESD 적용, 변환/에디션 추출 및 WIM 마운트 시 DISM에서 읽은 유효 Index/에디션 목록을 선택해야 합니다. 원본 경로 변경, 목록 조회 실패 또는 빈 목록에서는 실행하지 않습니다. WinPE 적용 키트도 목록을 표시하고 입력 Index를 DISM으로 검증합니다.
   - **캡처 목적 선택(배포용/백업용)**: 배포용에는 Sysprep 및 WinPE 오프라인 캡처 절차를 안내하지만 Sysprep·재부팅을 자동 실행하지 않습니다. 백업용에는 Sysprep/Generalize가 설치 상태를 바꿀 수 있어 부적절할 수 있음을 알립니다. 캡처 후 무결성/검증 옵션 상태를 보여 주고 WIM Index/에디션 정보를 바로 열 수 있습니다.
   - 캡처 완료 후 신규 WIM은 `Index 1`과 이미지 이름을 표시합니다. 기존 WIM에 추가한 경우 DISM 목록에서 실제 마지막 Index/이름을 확인하고 강조합니다.
   - Windows 11 LabConfig는 기본 해제이며 TPM 2.0, Secure Boot, RAM 옵션을 사용자가 각각 명시적으로 선택할 수 있고, 별도 전체 선택 프리셋도 기본 해제 상태로 제공합니다. `windowsPE` 패스의 XML 키 미리보기, 기존 XML과 선택 옵션 불일치 경고, 생성·저장·USB 복사 전 위험 재확인을 지원합니다. CPU/저장소 우회는 구현하지 않습니다.
   - 이미지 적용 후 `bcdboot`는 부팅 파일 구성 결과만 나타내며 실제 부팅 여부는 별도로 확인해야 합니다. 펌웨어 모드와 부팅 순서를 확인하고 대상 디스크에서 직접 부팅을 시험하도록 안내합니다.
   - **WinPE 배치 키트**: WinPE 환경용 `WinPE_Capture.bat`, `WinPE_Apply.bat`, `wimscript.ini` 원클릭 생성
   - **WIM 마운트 & 편집**: 조회한 Index/이름을 선택해 `/Mount-Image`, `/Commit`·`/Discard` 언마운트, 오프라인 드라이버(`/Add-Driver`) 및 `.msu`/`.cab` 패키지(`/Add-Package`) 주입
   - 언마운트 실패 시 DISM 오류/HRESULT와 읽기 전용 마운트 상태, 마운트 폴더·관리자·`/ScratchDir` 상태 및 최근 DISM 로그를 기록합니다. 실패한 명령을 재실행하거나 `/Cleanup-Wim`을 호출하지 않으며, commit/discard를 구분해 상태 확인을 안내합니다.
   - 마운트 탭의 **Mount status**는 DISM이 등록한 마운트 폴더, 원본 파일, Index, 읽기/쓰기 모드 및 상태를 읽기 전용 표로 조회하고 원본 출력도 제공합니다.
   - **Safe VHDX test**는 새 동적 VHDX만 생성해 GPT/NTFS 및 테스트 파일 쓰기를 확인하고 분리합니다. 로컬 고정 NTFS 볼륨, 관리자 권한 및 Hyper-V VHD cmdlet이 필요합니다. 기존 파일을 덮어쓰거나 물리 디스크를 선택하지 않으며, 만들어진 VHDX는 자동 삭제하지 않습니다.
   - 작업 전 사전 점검은 파일시스템/여유 공간/경로 충돌/Index/펌웨어·파티션 선택을 확인합니다. 기존 마운트와 비어 있지 않은 마운트 폴더를 차단하고, 현재 실행 중인 Windows와 겹치는 적용 대상은 거부합니다.
   - **로컬 작업 큐/재개**: 캡처·분할·변환/추출·마운트·적용 입력과 상태를 기록합니다. 캡처 큐와 프로필은 자동/수동 스레드 모드 및 수동 값을 함께 보존합니다. 앱 재시작 후 실행 중이던 항목은 중단 상태로 복원하며 자동 재실행하지 않습니다. 재개는 입력만 열고 Index 재조회, 사전 점검 및 위험 확인을 다시 거친 후 사용자가 시작합니다.
   - **이미지 프로필**: 엔진/압축/스레드/검증/무결성/제외 설정/부트 옵션/목적과 새 캡처 Index의 이름·설명을 저장·불러오기·복제·삭제할 수 있습니다. 기본 제공 `Default`와 `Deployment safe`는 수정/삭제할 수 없으며, 배포 프로필은 무결성 및 검증을 켭니다.
   - **배포 캡처 전 읽기 전용 점검**: 로그인 세션, 사용자 데이터 폴더 수, 제한된 제품 키 표식 및 예약 작업 경로 수를 위험 요약으로 안내합니다. 실제 값/계정/작업명/경로를 저장하지 않으며, 배포 적합성을 보증하지 않습니다.
   - **드라이버/패키지 인벤토리**: `.inf` 드라이버와 `.cab`/`.msu` 입력의 존재·형식·중복을 검사하고 DISM `/Get-Drivers` 또는 `/Get-Packages` 결과를 주입 전후 작업 로그에 표시합니다. 기록에는 경로/사용자명이 제거된 식별 목록을 DPAPI로 보호해 보관하고 작업 내역에서 검토할 수 있습니다. `/Commit`은 별도 명시적 확인이 필요합니다.
   - **개인정보 보호 기록**: 검색 가능한 작업 내역은 상태, 시간, 소요, Index, 엔진, SHA-256 및 경로 해시 식별자를 표시합니다. 입력 경로와 제외 내용은 현재 사용자 DPAPI로 보호하며, 실행 중 작업은 자동 재개하지 않습니다.
   - **autounattend.xml 생성기 및 단계 마법사**: 생성 시 설치 유형 → 기본 설정 → 선택적 디스크 템플릿 → Windows 11 하드웨어 우회 → 요약/검증/저장 5단계 마법사를 제공합니다. 이전/다음/취소와 단계 표시를 제공하며 고급 XML 편집 모드로 기존 편집기, XML 로드, 미리보기/Diff, pass 검증, 백업/복원을 사용할 수 있습니다. 파티션 템플릿과 LabConfig는 기본 해제이며 디스크 삭제 또는 우회 선택 시 별도 위험 확인이 필요합니다.
   - 디스크 템플릿 3단계에는 없음(권장), 디스크 번호 사용 범위, 기존 파티션 삭제 시 XML 생성만으로 즉시 삭제되지 않지만 설치 시 데이터가 지워질 수 있다는 내용을 Korean/English 상시 안내 패널로 표시합니다.
   - Windows SIM 검증 안내, 알려진 Setup pass/구조 검사, UEFI/GPT·BIOS/MBR 템플릿, Enterprise/Personal/Test 및 사용자 프로필, 로컬 계정·드라이버·Dynamic Update 설정, XML 미리보기/Diff, pass 요약, 기존 파일 백업/복원을 제공합니다. 창 크기와 최소 크기는 디스플레이 작업 영역에 맞춰 조정되며, 작은 화면의 옵션은 스크롤하고 하단 버튼 행은 줄바꿈에 맞춰 확장됩니다. 암호는 기본 입력되지 않으며 입력 시 응답 파일에 평문이 될 수 있어 저장 전에 확인하고, 프로필에는 DPAPI로 보호합니다. 앱은 Windows Setup이나 디스크를 변경하지 않습니다.
   - **USB FAT32 포맷 & 부팅 ISO 생성**: 이동식 USB FAT32 포맷(`bootsect` 연계) 및 ADK `oscdimg.exe` 기반 부팅 ISO 재생성
   - **작업 이력 뷰어**: 구조화된 작업 상태/실행 기록을 검색·필터링하고 입력을 안전하게 복원하며, 기존 `WimSplitter.log`도 별도 보존합니다.

5. **사용자 편의 기능**
   - 드라이브 여유 공간 사전 검사, 덮어쓰기 확인, 각 탭 로그 지우기/저장(`*.txt`), `5MB` 로그 자동 로테이션
   - 상단 `⚙ 설정` 창: `/ScratchDir` 지정, 절전 방지(`SetThreadExecutionState`), 디버그 로그, 임시 파일 자동/수동 정리, ISO 자동 해제, 기본값 복원
   - 단일 파일 다중 해시(`SHA-256 / SHA-1 / MD5`) 계산·복사 및 기대 해시값 비교기 지원
   - 다국어 UI (한국어 / English 실시간 전환) 및 사용자 설정(`WimSplitter.ini`) 저장/복원
   - 전체 컨트롤 다크 모드 / 라이트 모드 전환 및 High DPI 배율 대응
   - 메인 탭은 탭별로 은은한 배경색을 사용하고 선택 탭을 더 선명하게 표시합니다. 라이트/다크 모드의 글자 대비와 키보드 포커스를 유지하며, Windows 고대비 모드에서는 시스템 색을 사용합니다. 탭 제목과 한 줄 스크롤 동작은 변경하지 않습니다.
   - 기본 창은 크기 조정·최대화와 작업 영역 제약을 지원하며, 좁은 창의 상단 컨트롤은 여러 줄로 재배치됩니다. 탭은 긴 한국어/영어 안내문을 줄바꿈하고 필요한 경우 스크롤하며, 대화상자는 화면 작업 영역에 맞춰 크기 조정되고 줄바꿈 레이블에 따라 아래 컨트롤 간격을 조정합니다.
   - 실행 시 관리자 권한(UAC) 자동 확인 및 승인 요청

---

## 빌드 방법

별도의 Visual Studio 설치 없이 Windows 기본 .NET Framework 4.0+ 컴파일러(`csc.exe`)로 즉시 빌드할 수 있습니다.
`build-v5-auto.bat`는 `docs/patch_notes.md`의 첫 버전 헤딩을 단일 버전 원본으로 사용해 어셈블리 메타데이터와 `dist` 폴더의 실행 파일 이름을 자동 생성합니다. GitHub Actions도 태그와 같은 버전 헤딩인지 확인합니다.

```bat
build-v5-auto.bat
```

- 자동화/스크립트 환경에서 `pause` 없이 실행하려면:
  ```bat
  build-v5-auto.bat --no-pause
  ```
- 빌드 결과물: `dist\AhBi_WimToolkit-v1.20.0.exe`
- wimlib 캡처 기능을 사용하려면 실행 파일과 같은 위치에 `wimlib` 폴더 전체를 함께 배포해야 합니다. 폴더에는 x86/x64 실행 파일, DLL, 라이선스 고지 및 대응 소스 아카이브가 포함됩니다. 자세한 내용은 [`wimlib/README.txt`](../wimlib/README.txt)를 참고하세요.
- WinPE 포터블 번들은 `powershell -NoProfile -File .\build-v5-portable.ps1`로 생성하며, 결과는 `dist\AhBi_WimToolkit-Portable-v1.20.0`와 같은 이름의 `.zip`입니다. 번들 안의 `README.md`와 [WinPE 기능 호환성 감사](WINPE_COMPATIBILITY.md)를 확인하세요. installer-only GitHub Release 자산 정책은 변경하지 않습니다.

### WinPE 전용 모드 (v1.20.0)

WinPE에서 실행하면 진단 창이 .NET/WinPE-NetFx 실행 여부, 관리자 권한, x86/x64/ARM64, DISM, PowerShell/WMI/Storage 도구, wimlib 런타임 파일, 앱·임시·로그 위치의 쓰기 가능 여부를 표시합니다. 캡처와 파티션 초기화가 우선 노출되고 WIM Apply는 캡처 탭에서 열립니다. x86/x64는 번들 wimlib를 기본 선택하며 누락 시 자동으로 DISM으로 전환하지 않습니다. ARM64는 DISM만 지원합니다.

WinPE 캡처는 대상·원본·임시 볼륨, 출력 잠금, 여유 공간, 활성 Windows 겹침 및 DISM 마운트 충돌을 사전 점검합니다. Apply도 원본 Index와 대상 볼륨/여유 공간을 확인하며, 압축 이미지 확장 크기를 정확히 예측할 수 없음을 표시합니다. WinPE 복구 로그는 포터블 앱 폴더와 가능한 경우 캡처 출력 또는 Apply 원본 옆에 기록됩니다. 재부팅 후에도 보존하려면 앱/출력 위치가 지속 저장장치여야 합니다. 이 모드는 실제 PE optional component를 설치하거나 대체하지 않으며, 대상 PE에서의 라이브 검증은 별도로 필요합니다.

---

## 설치 및 업데이트

- `installer\WimSplitter.iss`는 앱과 필요한 x86/x64 wimlib 런타임을 개별 파일로 설치하는 Windows 설치 프로그램 정의입니다. 도움말·블로그 문서나 포터블 실행 파일을 설치 패키지에 넣지 않습니다. 라이선스 고지 및 대응 소스는 재배포 조건에 따라 포함됩니다.
- 대화형 설치는 기존 등록 설치를 교체하기 전에 확인합니다. 무인 설치는 `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-` 옵션을 지원하며, 기존 설치를 자동으로 교체합니다. 설치 프로그램은 사용자 설정/로그를 삭제하지 않습니다.
- 게시된 GitHub Release가 있으면 앱 시작 시 버전을 확인합니다. 새 버전 알림의 업데이트 버튼은 Release 페이지를 열며, 실행 파일을 몰래 내려받거나 자동 실행하지 않습니다. 설치 파일은 사용자가 확인 후 실행해야 합니다.
- 업데이트 확인은 GitHub API에 대한 아웃바운드 HTTPS 요청만 필요합니다. 앱의 기능은 로컬 이미지 관리이며 수신 연결을 열지 않으므로 방화벽 인바운드 예외를 만들지 않습니다.
- GitHub Actions는 `vMAJOR.MINOR.PATCH` 태그에서 Windows 앱을 빌드하고, Release에는 설치 프로그램 하나만 자산으로 첨부합니다. 이 저장소는 Windows만 지원하며 APK/iOS 빌드 job은 없습니다.
- Release 설명에는 설치 프로그램의 SHA-256이 기록됩니다. 다운로드 후 다음 명령으로 확인하고 Release 설명의 해시와 비교하세요. 체크섬 파일은 별도 Release 자산으로 업로드하지 않습니다.
  ```powershell
  Get-FileHash .\AhBi_WimToolkit-Setup-v1.20.0.exe -Algorithm SHA256
  ```
- 푸시 전용 스크립트 `push-to-github.bat`는 `.gitignore`에 포함되어 저장소에 올라가지 않습니다. 이 스크립트는 예상 원격 URL, GitHub noreply 커밋 이메일 및 명시된 파일 목록을 확인한 후에만 동작합니다. 현 로컬 작업 폴더에는 Git 메타데이터와 remote가 없으므로 아래 URL은 게시 대상 설정값이며, 실제 저장소/Release 존재를 의미하지 않습니다.

## Windows 11 하드웨어 요구사항 및 선택형 LabConfig

- **지원되는 해결책을 먼저 사용하세요**: Microsoft의 요구사항을 충족하는 장치가 권장됩니다. [PC Health Check](https://aka.ms/GetPCHealthCheckApp)로 호환성을 확인하고, 펌웨어에서 TPM 2.0 및 Secure Boot을 지원·활성화할 수 있는지 확인하세요. 최소 요구사항에는 호환 CPU, RAM 4GB, 저장공간 64GB, UEFI Secure Boot 기능 및 TPM 2.0이 포함됩니다.
- **비공식 옵션**: TPM 2.0, Secure Boot, RAM 체크박스와 선택형 전체 프리셋은 모두 기본 해제입니다. 현재 생성되는 키와 `windowsPE` 단계가 UI에 미리 표시되며, 별도 선택 확인 없이는 XML에 추가되지 않습니다. 선택된 설정과 기존 편집 XML의 키가 다르면 생성 전에 확인을 요구합니다. 저장 및 설치 USB 루트 복사 때도 별도 재확인을 합니다. Windows Setup 전에 설치 USB 루트에 응답 파일이 있어야 하며, WIM 적용 후 `Windows\\Panther\\unattend.xml`로 복사하는 경로에서는 LabConfig 명령이 실행되지 않습니다. 이 경로는 해당 응답 파일 복사를 막고, WinPE 적용 배치 파일도 지원/미검증 키를 감지해 같은 안내를 표시합니다.
- **지원 및 위험**: LabConfig는 Microsoft에서 지원하는 우회 방법이 아닙니다. Microsoft는 요구사항 미달 장치에 Windows 11 설치를 권장하지 않으며 호환성 문제, 지원 부재 및 업데이트(보안 업데이트 포함) 미보장을 알립니다. 설치 옵션이 이후 미디어에서 동일하게 작동한다는 보장도 없습니다. 앱은 우회를 자동 적용하지 않고, 레지스트리·디스크를 직접 변경하지 않습니다.
- **제공하지 않는 우회**: CPU 및 저장공간 검사 우회는 현재 공식 문서나 최신 신뢰 가능한 자료에서 효과가 검증된 단일 LabConfig 옵션을 확인하지 못했습니다. CPU/저장소 키를 XML에 임의로 추가하지 않습니다. 사용자가 불러온 XML에 `BypassCPUCheck`/`BypassStorageCheck`가 있으면 미검증으로 표시해 확인을 요구하지만, 이 앱은 그러한 키를 생성하지 않습니다. 이 키들을 거쳐도 설치가 진행된다는 보장은 없습니다.

### 출처 확인 (2026-12-11)

- Microsoft, [Windows 11 minimum system requirements](https://www.microsoft.com/en-us/windows/windows-11-specifications) — 지원되는 하드웨어 요구사항.
- Microsoft Support, [Windows 11 on devices that don't meet minimum system requirements](https://support.microsoft.com/en-us/windows/experience/compatibility/windows-11-on-devices-that-don-t-meet-minimum-system-requirements) — 비권장, 지원 및 업데이트 미보장 경고.
- Microsoft Learn, [Microsoft-Windows-Setup RunSynchronous](https://learn.microsoft.com/en-us/windows-hardware/customize/desktop/unattend/microsoft-windows-setup-runsynchronous) — 응답 파일 명령 설정 문서; LabConfig 우회를 Microsoft가 승인한다는 뜻은 아닙니다.
- Rufus, [FAQ](https://github.com/pbatard/rufus/wiki/FAQ) (page reports edited 2026-12-07) and pinned [Windows User Experience source](https://github.com/pbatard/rufus/blob/e1eefa7817b011211a9dfec3c1ffc0df06712caa/src/wue.c) — checked 2026-12-11. The source lists `BypassTPMCheck`, `BypassSecureBootCheck`, and `BypassRAMCheck` for its Windows Setup flow. This is third-party implementation evidence, not Microsoft support or proof of universal effectiveness. It provides no basis here for adding CPU/storage bypass keys.

---

## 시스템 요구 사항

- **운영체제**: Windows 10 / Windows 11 및 `dism.exe` 지원 환경
- **권한**: 관리자 권한 (실행 시 UAC 자동 요청)
- **빌드 환경(소스 컴파일 시)**: .NET Framework 4.0 이상 (`csc.exe` 내장), Inno Setup 6 (설치 프로그램 빌드 시)

---

## 제작자 및 공식 채널 안내

- **개발자 / 저작권**: AhBiYout
- **개발자 GitHub 프로필**: https://github.com/AhBiYout-all
- **GitHub 저장소**: https://github.com/ahbiyout-all/AhBi_WimToolkit
- **버그 제보**: https://github.com/ahbiyout-all/AhBi_WimToolkit/issues
- **공식 블로그**: https://ahbiyoutvibe.blogspot.com/
- **소속 회사**: (주)청운정보시스템 / CISNet (https://www.cisnet.co.kr/)

### 저작권 및 라이선스

- AhBi_WimToolkit 애플리케이션 소스는 루트 [`LICENSE`](../LICENSE)에 명시된 MIT License (`SPDX-License-Identifier: MIT`)로 제공하며, 저작권 표시는 `Copyright (c) 2026 AhBiYout`입니다.
- MIT License는 이 애플리케이션 소스에만 적용됩니다. 번들된 wimlib 및 기타 외부 구성요소는 각자의 라이선스와 고지를 따르며, 이를 앱의 MIT License로 대체하지 않습니다. [제3자 고지 색인](../THIRD-PARTY-NOTICES.md)은 해당 구성요소와 전체 고지 경로를 안내하고, 원본 라이선스 파일과 대응 소스는 `wimlib\licenses` 및 `wimlib\source`에 별도로 보존됩니다.
- 포터블 번들과 설치 프로그램에는 앱의 `LICENSE` 및 제3자 고지 색인을 포함하고, 외부 구성요소의 개별 라이선스/고지도 해당 구성요소와 함께 보존합니다.

### 공개 저장소 상태

- 문서 작성 시점에 이 로컬 폴더에는 Git 메타데이터와 remote가 없습니다. 위 GitHub 주소는 의도된 대상 경로이며, 원격 저장소·파일·Release의 존재나 내용은 확인되지 않았습니다.
- 배포 helper는 명시적 파일 allowlist와 개인정보 검사를 사용하며 `push-to-github.bat` 및 생성 산출물은 제외합니다. `.gitignore`에도 해당 스크립트와 로컬/생성 파일 제외 규칙이 있습니다. 현재 allowlist에는 `tests` 폴더가 포함되지 않습니다.
