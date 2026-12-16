// CsWin32 generates its types under the global `Windows.Win32` namespace —
// which collides with our own `WindowsWorkspaceManager.Core.Windows`
// namespace in simple-name lookup. Global aliases (fully qualified) keep
// every file's references unambiguous.
// NOTE: the generated PInvoke class itself is imported per-file via `using Windows.Win32;`
// (namespace using) — an alias directive targeting a source-generated type
// does not bind in Roslyn (CS0234), namespace usings do.
global using BOOL = global::Windows.Win32.Foundation.BOOL;
global using COLORREF = global::Windows.Win32.Foundation.COLORREF;
global using HANDLE = global::Windows.Win32.Foundation.HANDLE;
global using HINSTANCE = global::Windows.Win32.Foundation.HINSTANCE;
global using HMODULE = global::Windows.Win32.Foundation.HMODULE;
global using HRESULT = global::Windows.Win32.Foundation.HRESULT;
global using HWND = global::Windows.Win32.Foundation.HWND;
global using PWSTR = global::Windows.Win32.Foundation.PWSTR;
global using RECT = global::Windows.Win32.Foundation.RECT;
global using DWMWINDOWATTRIBUTE = global::Windows.Win32.Graphics.Dwm.DWMWINDOWATTRIBUTE;
global using PROCESS_ACCESS_RIGHTS = global::Windows.Win32.System.Threading.PROCESS_ACCESS_RIGHTS;
global using PROCESS_NAME_FORMAT = global::Windows.Win32.System.Threading.PROCESS_NAME_FORMAT;
global using HOT_KEY_MODIFIERS = global::Windows.Win32.UI.Input.KeyboardAndMouse.HOT_KEY_MODIFIERS;
global using HWINEVENTHOOK = global::Windows.Win32.UI.Accessibility.HWINEVENTHOOK;
global using WINEVENTPROC = global::Windows.Win32.UI.Accessibility.WINEVENTPROC;
global using GET_ANCESTOR_FLAGS = global::Windows.Win32.UI.WindowsAndMessaging.GET_ANCESTOR_FLAGS;
global using GET_WINDOW_CMD = global::Windows.Win32.UI.WindowsAndMessaging.GET_WINDOW_CMD;
global using LAYERED_WINDOW_ATTRIBUTES_FLAGS = global::Windows.Win32.UI.WindowsAndMessaging.LAYERED_WINDOW_ATTRIBUTES_FLAGS;
global using SET_WINDOW_POS_FLAGS = global::Windows.Win32.UI.WindowsAndMessaging.SET_WINDOW_POS_FLAGS;
global using WINDOW_LONG_PTR_INDEX = global::Windows.Win32.UI.WindowsAndMessaging.WINDOW_LONG_PTR_INDEX;
global using HDC = global::Windows.Win32.Graphics.Gdi.HDC;
global using HMONITOR = global::Windows.Win32.Graphics.Gdi.HMONITOR;
global using MONITORENUMPROC = global::Windows.Win32.Graphics.Gdi.MONITORENUMPROC;
global using MONITORINFO = global::Windows.Win32.Graphics.Gdi.MONITORINFO;
global using MONITOR_FROM_FLAGS = global::Windows.Win32.Graphics.Gdi.MONITOR_FROM_FLAGS;
global using LPARAM = global::Windows.Win32.Foundation.LPARAM;
global using WPARAM = global::Windows.Win32.Foundation.WPARAM;
global using WNDENUMPROC = global::Windows.Win32.UI.WindowsAndMessaging.WNDENUMPROC;
global using SHOW_WINDOW_CMD = global::Windows.Win32.UI.WindowsAndMessaging.SHOW_WINDOW_CMD;
