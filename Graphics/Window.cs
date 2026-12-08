using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Silk.NET.GLFW;

namespace BlockCircuit.Graphics;

/// <summary>The GLFW window, per-frame input state and frame pacing. All calls belong to one thread.</summary>
public static unsafe partial class Gfx
{
    const int KeyCount = 512;
    static Glfw glfw = null!;
    static WindowHandle* window;
    static ConfigFlags configFlags;
    static readonly bool[] keyDown = new bool[KeyCount], keyPressed = new bool[KeyCount], keyRepeated = new bool[KeyCount];
    static readonly bool[] buttonDown = new bool[8], buttonPressed = new bool[8], buttonReleased = new bool[8];
    static readonly Queue<int> typed = new();
    static readonly List<string> dropped = [];
    static float wheel;
    static Vector2 mouse, mouseDelta;
    static bool cursorHidden, cursorInside, resetMouse = true;
    static KeyboardKey exitKey = KeyboardKey.Escape;
    static int targetFps, framesThisSecond, fps;
    static long lastFrame, secondStart;
    static float frameTime;
    // GLFW keeps only the native pointer, so the delegates must stay referenced.
    static GlfwCallbacks.KeyCallback? onKey;
    static GlfwCallbacks.CharCallback? onChar;
    static GlfwCallbacks.MouseButtonCallback? onButton;
    static GlfwCallbacks.ScrollCallback? onScroll;
    static GlfwCallbacks.CursorEnterCallback? onEnter;
    static GlfwCallbacks.DropCallback? onDrop;

    /// <summary>Changes whenever a new window and graphics device are created.</summary>
    public static int Generation { get; private set; }

    public static void SetConfigFlags(ConfigFlags flags) => configFlags = flags;

    public static void InitWindow(int width, int height, string title)
    {
        if (window != null) throw new InvalidOperationException("The window is already open.");
        glfw = Glfw.GetApi();
        if (!glfw.Init()) throw new InvalidOperationException("Could not initialize the window system.");
        glfw.WindowHint(WindowHintClientApi.ClientApi, ClientApi.NoApi);
        glfw.WindowHint(WindowHintBool.Resizable, configFlags.HasFlag(ConfigFlags.ResizableWindow));
        window = glfw.CreateWindow(width, height, title, null, null);
        if (window == null) throw new InvalidOperationException("Could not open a window.");

        Array.Clear(keyDown); Array.Clear(buttonDown);
        ClearFrameInput();
        dropped.Clear();
        cursorHidden = false; cursorInside = false; resetMouse = true; exitKey = KeyboardKey.Escape;
        glfw.SetKeyCallback(window, onKey = (_, key, _, action, _) =>
        {
            int code = (int)key;
            if ((uint)code >= KeyCount) return;
            if (action == InputAction.Press) keyDown[code] = keyPressed[code] = true;
            else if (action == InputAction.Release) keyDown[code] = false;
            else keyRepeated[code] = true;
        });
        glfw.SetCharCallback(window, onChar = (_, codepoint) => { if (typed.Count < 64) typed.Enqueue((int)codepoint); });
        glfw.SetMouseButtonCallback(window, onButton = (_, button, action, _) =>
        {
            int code = (int)button;
            if ((uint)code >= buttonDown.Length) return;
            if (action == InputAction.Press) buttonDown[code] = buttonPressed[code] = true;
            else if (action == InputAction.Release) { buttonDown[code] = false; buttonReleased[code] = true; }
        });
        glfw.SetScrollCallback(window, onScroll = (_, _, y) => wheel += (float)y);
        glfw.SetCursorEnterCallback(window, onEnter = (_, entered) => cursorInside = entered);
        glfw.SetDropCallback(window, onDrop = (_, count, paths) =>
        {
            dropped.Clear();
            var names = (byte**)paths;
            for (int i = 0; i < count && i < 16; i++) dropped.Add(Marshal.PtrToStringUTF8((nint)names[i]) ?? "");
        });
        Gpu.Initialize(glfw, window, configFlags.HasFlag(ConfigFlags.Msaa4xHint) ? 4 : 1);
        Generation++;
        lastFrame = secondStart = Stopwatch.GetTimestamp();
        frameTime = 0; fps = framesThisSecond = 0;
    }

    public static bool IsWindowReady() => window != null;

    public static void CloseWindow()
    {
        if (window == null) return;
        try { Gpu.Shutdown(); }
        finally
        {
            glfw.DestroyWindow(window);
            window = null;
            glfw.Terminate();
        }
    }

    public static bool WindowShouldClose() => glfw.WindowShouldClose(window) || exitKey != KeyboardKey.Null && keyPressed[(int)exitKey];
    public static void SetExitKey(KeyboardKey key) => exitKey = key;
    public static void SetWindowMinSize(int width, int height) => glfw.SetWindowSizeLimits(window, width, height, -1, -1);
    public static void SetWindowSize(int width, int height) { glfw.SetWindowSize(window, width, height); glfw.PollEvents(); }
    public static int GetScreenWidth() { glfw.GetWindowSize(window, out int width, out _); return Math.Max(1, width); }
    public static int GetScreenHeight() { glfw.GetWindowSize(window, out _, out int height); return Math.Max(1, height); }

    public static void SetTargetFPS(int value) => targetFps = Math.Max(0, value);
    public static int GetFPS() => fps;
    public static float GetFrameTime() => frameTime;
    public static double GetTime() => glfw.GetTime();

    /// <summary>Presents the frame, waits for the frame limit, then gathers the next frame's input.</summary>
    public static void EndDrawing()
    {
        Gpu.EndFrame();
        if (targetFps > 0)
        {
            double wanted = 1.0 / targetFps;
            double remaining = wanted - Stopwatch.GetElapsedTime(lastFrame).TotalSeconds;
            if (remaining > .002) Thread.Sleep((int)((remaining - .0015) * 1000));
            while (Stopwatch.GetElapsedTime(lastFrame).TotalSeconds < wanted) Thread.SpinWait(50);
        }
        long now = Stopwatch.GetTimestamp();
        frameTime = (float)Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds;
        lastFrame = now;
        framesThisSecond++;
        double window1 = Stopwatch.GetElapsedTime(secondStart, now).TotalSeconds;
        if (window1 >= .5) { fps = (int)Math.Round(framesThisSecond / window1); framesThisSecond = 0; secondStart = now; }
        PollInput();
    }

    static void ClearFrameInput()
    {
        Array.Clear(keyPressed); Array.Clear(keyRepeated);
        Array.Clear(buttonPressed); Array.Clear(buttonReleased);
        typed.Clear();
        wheel = 0;
    }

    static void PollInput()
    {
        ClearFrameInput();
        glfw.PollEvents();
        glfw.GetCursorPos(window, out double x, out double y);
        var position = new Vector2((float)x, (float)y);
        // Switching cursor mode moves the pointer; that jump must not turn the camera.
        mouseDelta = resetMouse ? Vector2.Zero : position - mouse;
        resetMouse = false;
        mouse = position;
    }

    public static bool IsKeyDown(KeyboardKey key) => keyDown[(int)key];
    public static bool IsKeyPressed(KeyboardKey key) => keyPressed[(int)key];
    public static bool IsKeyPressedRepeat(KeyboardKey key) => keyRepeated[(int)key];
    public static int GetCharPressed() => typed.TryDequeue(out int value) ? value : 0;
    public static bool IsMouseButtonDown(MouseButton button) => buttonDown[(int)button];
    public static bool IsMouseButtonPressed(MouseButton button) => buttonPressed[(int)button];
    public static bool IsMouseButtonReleased(MouseButton button) => buttonReleased[(int)button];
    public static float GetMouseWheelMove() => wheel;
    public static Vector2 GetMousePosition() => mouse;
    public static Vector2 GetMouseDelta() => mouseDelta;
    public static bool IsCursorOnScreen() => cursorInside;
    public static bool IsCursorHidden() => cursorHidden;

    public static void DisableCursor() => SetCursor(true);
    public static void EnableCursor() => SetCursor(false);
    static void SetCursor(bool hidden)
    {
        cursorHidden = hidden;
        glfw.SetInputMode(window, CursorStateAttribute.Cursor, hidden ? CursorModeValue.CursorDisabled : CursorModeValue.CursorNormal);
        resetMouse = true;
    }

    // GLFW text is UTF-8 on every platform, so it is converted explicitly.
    public static string GetClipboardText()
    {
        var read = (delegate* unmanaged[Cdecl]<WindowHandle*, byte*>)glfw.Context.GetProcAddress("glfwGetClipboardString");
        return Marshal.PtrToStringUTF8((nint)read(window)) ?? "";
    }
    public static void SetClipboardText(string text)
    {
        var write = (delegate* unmanaged[Cdecl]<WindowHandle*, byte*, void>)glfw.Context.GetProcAddress("glfwSetClipboardString");
        fixed (byte* utf8 = System.Text.Encoding.UTF8.GetBytes(text + " ")) write(window, utf8);
    }

    /// <summary>Files dropped on the window since the previous call.</summary>
    public static string[] TakeDroppedFiles()
    {
        var files = dropped.ToArray();
        dropped.Clear();
        return files;
    }
}
