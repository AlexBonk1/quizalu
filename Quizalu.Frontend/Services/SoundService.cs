using Microsoft.JSInterop;

namespace Quizalu.Frontend.Services;

public class SoundService
{
    private readonly IJSRuntime _js;
    private readonly IBrowserLocalStorage _localStorage;
    private const string MuteKey = "quizalu_sound_muted";

    public bool IsMuted { get; private set; }

    public SoundService(IJSRuntime js, IBrowserLocalStorage localStorage)
    {
        _js = js;
        _localStorage = localStorage;
    }

    public async Task InitializeAsync()
    {
        IsMuted = await _localStorage.GetAsync<bool>(MuteKey);
    }

    public async Task ToggleMuteAsync()
    {
        IsMuted = !IsMuted;
        await _localStorage.SetAsync(MuteKey, IsMuted);
    }

    public async Task PlayHintClickAsync()
    {
        if (IsMuted) return;
        try
        {
            await _js.InvokeVoidAsync("quizaluAudio.playHintClick");
        }
        catch { }
    }

    public async Task PlayCorrectChordAsync()
    {
        if (IsMuted) return;
        try
        {
            await _js.InvokeVoidAsync("quizaluAudio.playCorrectChord");
        }
        catch { }
    }
}
