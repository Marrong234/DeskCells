using System.Globalization;
using System.Windows;

namespace DeskCells;

/// <summary>
/// Everything the program says, in English and Korean. XAML refers to a text as {DynamicResource T.Key}, so that it changes
/// as soon as another language is chosen; code asks for it when it is needed.
/// </summary>
internal static class Texts
{
    public const string English = "en", Korean = "ko";

    /// <summary>Each language in its own words, so that it can be found from any other one.</summary>
    public static readonly IReadOnlyList<Choice> Languages = [new(Korean, "한국어"), new(English, "English")];

    internal static readonly IReadOnlyDictionary<string, (string English, string Korean)> All = new Dictionary<string, (string, string)>
    {
        // Title bar
        ["WindowTitle"] = ("DeskCells Settings", "DeskCells 설정"),
        ["Settings"] = ("Settings", "설정"),
        ["Close"] = ("Close", "닫기"),
        ["CloseTip"] = ("Close the settings. Your zones stay on the desktop.", "설정창을 닫습니다. 구역은 바탕화면에 그대로 남습니다."),
        ["Maximize"] = ("Maximize", "최대화"),
        ["Restore"] = ("Restore", "이전 크기로"),
        ["Minimize"] = ("Minimize", "최소화"),
        ["Undo"] = ("Undo", "실행 취소"),
        ["UndoTip"] = ("Undo (Ctrl+Z)", "실행 취소 (Ctrl+Z)"),
        ["Redo"] = ("Redo", "다시 실행"),
        ["RedoTip"] = ("Redo (Ctrl+Y)", "다시 실행 (Ctrl+Y)"),

        // Footer
        ["Autostart"] = ("Start with Windows", "Windows 시작 시 자동 실행"),
        ["Quit"] = ("Quit and hide zones", "종료하고 구역 숨기기"),
        ["QuitTip"] = ("Ends DeskCells. Your zones are saved and come back the next time you start it.",
            "DeskCells를 종료합니다. 구역은 저장되며 다음에 실행하면 다시 나타납니다."),
        ["Theme"] = ("Theme", "테마"),
        ["ThemeTip"] = ("Auto uses Dock when Windows is in light mode and Orbit when it is in dark mode.",
            "자동은 Windows가 라이트 모드이면 Dock, 다크 모드이면 Orbit을 사용합니다."),
        ["Theme.Auto"] = ("Auto", "자동"),
        ["Theme.Dock"] = ("Dock (light)", "Dock (밝게)"),
        ["Theme.Orbit"] = ("Orbit (dark)", "Orbit (어둡게)"),
        ["Language"] = ("Language", "언어"),

        // Saving
        ["SaveAgain"] = ("Try again now", "지금 다시 시도"),
        ["SaveProblem"] = ("Your last changes could not be saved. DeskCells keeps trying. {0}", "마지막 변경 내용을 저장하지 못했습니다. 계속 다시 시도합니다. {0}"),
        ["CloseAnyway"] = ("{0}\n\nClose anyway? The last changes are lost when DeskCells quits.",
            "{0}\n\n그래도 닫을까요? DeskCells를 종료하면 마지막 변경 내용이 사라집니다."),
        ["Backup"] = ("Part of the zone file could not be read. The original was kept here:\n{0}", "구역 파일의 일부를 읽지 못했습니다. 원본은 여기에 보관했습니다.\n{0}"),

        // Zone list
        ["MyZones"] = ("My zones", "내 구역"),
        ["NoZones"] = ("No zones yet. Make one by dragging around the icons on your desktop.", "아직 구역이 없습니다. 바탕화면의 아이콘 주위를 드래그해 만들어 보세요."),
        ["NewZone"] = ("New zone", "새 구역"),
        ["NewZoneTip"] = ("New zone (Ctrl+N)", "새 구역 (Ctrl+N)"),
        ["Cancel"] = ("Cancel", "취소"),
        ["Duplicate"] = ("Duplicate", "복제"),
        ["DuplicateTip"] = ("Duplicate (Ctrl+D)", "복제 (Ctrl+D)"),
        ["Delete"] = ("Delete", "삭제"),
        ["DeleteTip"] = ("Delete (Del)", "삭제 (Del)"),
        ["DeleteQuestion"] = ("Delete the zone '{0}'? Your icons stay where they are.", "'{0}' 구역을 삭제할까요? 아이콘은 그대로 있습니다."),
        ["NewName"] = ("Zone {0}", "구역 {0}"),
        ["CopyName"] = ("{0} copy", "{0} 사본"),
        ["Edit"] = ("Edit shape and label", "모양과 이름표 편집"),
        ["DoneEditing"] = ("Done editing", "편집 완료"),

        // Zone
        ["Zone"] = ("Zone", "구역"),
        ["Name"] = ("Name", "이름"),
        ["NameTip"] = ("Rename (F2)", "이름 바꾸기 (F2)"),
        ["BorderStyle"] = ("Border style", "테두리 스타일"),
        ["BorderColor"] = ("Border color", "테두리 색"),
        ["BorderThickness"] = ("Border thickness", "테두리 두께"),
        ["BorderTransparency"] = ("Border transparency", "테두리 투명도"),
        ["FillTransparency"] = ("Fill transparency", "채우기 투명도"),
        ["Corners"] = ("Corners", "모서리"),
        ["Square"] = ("Square", "각지게"),
        ["Round"] = ("Round", "둥글게"),

        // Copying the look
        ["ApplyToOthers"] = ("Apply to other zones", "다른 구역에도 적용"),
        ["ApplyWhat"] = ("Copy from this zone", "이 구역에서 가져올 것"),
        ["ApplyBorder"] = ("Border and transparency", "테두리와 투명도"),
        ["ApplyColors"] = ("Colors", "색"),
        ["ApplyText"] = ("Font and text size", "글꼴과 글자 크기"),
        ["ApplyOne"] = ("Apply to 1 other zone", "다른 구역 1개에 적용"),
        ["ApplyMany"] = ("Apply to {0} other zones", "다른 구역 {0}개에 적용"),

        // Label
        ["Label"] = ("Label", "이름표"),
        ["ResetLabel"] = ("Reset size and position", "크기와 위치 초기화"),
        ["Font"] = ("Font", "글꼴"),
        ["TextSize"] = ("Text size", "글자 크기"),
        ["TextColor"] = ("Text color", "글자 색"),
        ["TextColorTip"] = ("Automatic is black or white, whichever is easier to read on the background.", "자동은 검은색과 흰색 중 배경에서 더 잘 읽히는 색입니다."),
        ["Background"] = ("Background", "배경"),
        ["Automatic"] = ("Automatic", "자동"),
        ["SameAsBorder"] = ("Same as border", "테두리와 같게"),

        // Palette
        ["OpenPalette"] = ("Open palette", "색상표 열기"),
        ["ThemeColors"] = ("Theme colors", "테마 색"),
        ["StandardColors"] = ("Standard colors", "표준 색"),
        ["MoreColors"] = ("More colors...", "다른 색..."),
        ["ColorProblem"] = ("Type 6 digits from 0 to F, like #00C8FF", "0~F로 6자리를 입력하세요. 예: #00C8FF"),

        // Editing on the desktop
        ["Shape"] = ("Shape", "모양"),
        ["ShapeHelp"] = ("Arrow keys move the zone. Space picks the next corner, and then the arrow keys move that corner. Insert adds a corner, Delete removes it.",
            "화살표 키로 구역을 옮깁니다. 스페이스바로 다음 꼭짓점을 고르면 화살표 키가 그 꼭짓점을 옮깁니다. Insert는 꼭짓점을 추가하고 Delete는 제거합니다."),
        ["ShapeMouse"] = ("Large dot: drag to move, right-click to remove\nSmall dot: drag to add a corner\nInside the zone: drag to move all of it\nLabel: drag, double-click to rename",
            "큰 점: 드래그해 이동, 우클릭해 제거\n작은 점: 드래그해 꼭짓점 추가\n구역 안쪽: 드래그해 전체 이동\n이름표: 드래그해 이동, 더블클릭해 이름 변경"),
        ["ShapeKeyboard"] = ("Square on the label: drag to resize\nArrow keys: move the zone or picked corner\nSpace: pick a corner. Ins, Del: add, remove\nCtrl+Z: undo. Esc: finish",
            "이름표의 네모: 드래그해 크기 조절\n화살표 키: 구역이나 고른 꼭짓점 이동\nSpace: 꼭짓점 선택, Ins·Del: 추가·제거\nCtrl+Z: 실행 취소, Esc: 완료"),
        ["Draw"] = ("Draw a new zone", "새 구역 그리기"),
        ["DrawHelp"] = ("Drag around icons on the desktop. Or press Enter to put a zone in the middle of the screen. Escape cancels.",
            "바탕화면에서 아이콘 주위를 드래그하세요. Enter 키를 누르면 화면 가운데에 구역을 만들고, Esc 키를 누르면 취소합니다."),
        ["DrawMouse"] = ("Drag on the desktop, around the icons\nthat belong together.", "바탕화면에서 함께 묶을 아이콘 주위를\n드래그하세요."),
        ["DrawKeyboard"] = ("Enter: put a zone in the middle instead\nEsc: cancel", "Enter: 화면 가운데에 만들기\nEsc: 취소"),
        ["DrawOnDesktop"] = ("Drag around your icons to make a zone", "아이콘 주위를 드래그해 구역을 만드세요"),

        // Border styles, by the name that is saved
        ["Style.Solid"] = ("Solid", "실선"),
        ["Style.Minimal"] = ("Minimal", "미니멀"),
        ["Style.Dashed"] = ("Dashed", "점선"),
        ["Style.Zigzag"] = ("Zigzag", "지그재그"),
        ["Style.Neon"] = ("Neon", "네온"),
        ["Style.Journal"] = ("Journal", "저널"),
        ["Style.Block"] = ("Block", "블록"),
        ["Style.Cyber"] = ("Cyber", "사이버"),
        ["Style.Stitch"] = ("Stitch", "스티치"),
        ["Style.Spring"] = ("Spring", "봄"),
        ["Style.Summer"] = ("Summer", "여름"),
        ["Style.Autumn"] = ("Autumn", "가을"),
        ["Style.Winter"] = ("Winter", "겨울"),
        ["Style.Art Deco"] = ("Art Deco", "아르데코"),
        ["Style.Circuit"] = ("Circuit", "회로"),
        ["Style.Contour"] = ("Contour", "등고선"),
        ["Style.Memphis"] = ("Memphis", "멤피스"),
        ["Style.Fret"] = ("Fret", "그리스 무늬"),
        ["Style.Glass"] = ("Glass", "유리"),
        ["Style.Ridge"] = ("Ridge", "능선"),
    };

    public static string Language { get; private set; } = English;

    /// <summary>The chosen language. Without a choice, or with one this version does not know, it follows Windows.</summary>
    public static string Find(string? language) => Languages.Any(l => l.Key == language) ? language!
        : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Korean ? Korean : English;

    /// <summary>Switches the language, and every text in XAML with it.</summary>
    public static void Use(string? language, ResourceDictionary resources)
    {
        Language = Find(language);
        foreach (var key in All.Keys)
            resources["T." + key] = Get(key);
    }

    public static string Get(string key) => Language == Korean ? All[key].Korean : All[key].English;

    public static string Get(string key, object value) => string.Format(CultureInfo.CurrentCulture, Get(key), value);
}

/// <summary>An entry of a drop-down list: what is saved, and what the user reads.</summary>
internal sealed record Choice(string Key, string Text)
{
    public override string ToString() => Text; // Also what a screen reader says.
}
