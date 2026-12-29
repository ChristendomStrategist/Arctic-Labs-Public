#!/bin/bash
# Hearthstone Maccess for Mac: what the app and the background helper say, in the same voice and at the same speed as
# the mod's system voice (player request, 29 November 2026: the app used macOS's default voice at its slow default
# speed). Like the mod (MacSpeech.ConfigureSystemVoice, VoiceSettings): the voice, volume and pitch chosen in the mod
# options (Accessibility/macos-voice.txt, macos-voice-volume.txt, macos-voice-pitch.txt), or VoiceOver's voice while
# VoiceOver is running; and the speed from macos-voice-rate.txt (Shift+F11/F12 in the game), else VoiceOver's when it's
# VoiceOver's voice. Falls back to plain /usr/bin/say. Sourced by launch.sh (the apps) and keep-mod-installed.sh (the
# helper); defines say().

# The JavaScript for osascript (a function, not a here-document inside $(...), which macOS's bash 3.2 misparses)
speaker_js() {
    cat <<'JS'
ObjC.import('AppKit');
ObjC.import('Foundation');
function run(argv) {
    var text = argv[0] || "", folder = argv[1] || "";
    if (!text) return "";
    function setting(name) {
        try {
            return String(ObjC.unwrap($.NSString.stringWithContentsOfFileEncodingError(folder + "/" + name + ".txt", $.NSUTF8StringEncoding, null)) || "").trim();
        } catch (e) { return ""; }
    }
    function number(name, least, most) { // null when the player never changed it
        var n = parseInt(setting(name), 10);
        return isNaN(n) ? null : Math.max(least, Math.min(most, n));
    }
    var voiceOver = false;
    try {
        var apps = $.NSWorkspace.sharedWorkspace.runningApplications;
        for (var i = 0; i < apps.count; i++) {
            if (ObjC.unwrap(apps.objectAtIndex(i).bundleIdentifier) === "com.apple.VoiceOver") { voiceOver = true; break; }
        }
    } catch (e) {}
    var voiceId = null, voiceOverWpm = 0;
    if (voiceOver) {
        try {
            var prefs = $.NSUserDefaults.alloc.initWithSuiteName("com.apple.SpeakSelection");
            var selections = ObjC.deepUnwrap(prefs.objectForKey("VoiceOverDefaultVoiceSelections")) || [];
            for (var j = 0; j < selections.length; j++) {
                var s = selections[j];
                if (!s || typeof s !== "object" || Array.isArray(s)) continue;
                voiceId = s.voiceId || s.voiceIdentifier || null;
                var rate = typeof s.rate === "number" ? s.rate : 0.5, min = 175, max = 900;
                if (s.voiceSettings && typeof s.voiceSettings === "object") {
                    if (typeof s.voiceSettings.minRate === "number") min = s.voiceSettings.minRate;
                    if (typeof s.voiceSettings.maxRate === "number") max = s.voiceSettings.maxRate;
                }
                rate = Math.max(0, Math.min(1, rate));
                voiceOverWpm = Math.round(min + rate * (max - min));
                break;
            }
        } catch (e) {}
    }
    function make(id) {
        var s = id ? $.NSSpeechSynthesizer.alloc.initWithVoice(id) : null;
        return s && !s.isNil() ? s : null;
    }
    function isHere(id) { // for a voice that isn't there, macOS answers with one that is
        try {
            return !!id && ObjC.unwrap($.NSSpeechSynthesizer.attributesForVoice(id).objectForKey("VoiceIdentifier")) === id;
        } catch (e) { return false; }
    }
    var chosen = setting("macos-voice"), synth = isHere(chosen) ? make(chosen) : null;
    if (synth) voiceOverWpm = 0; // that was the speed of VoiceOver's voice
    else synth = make(voiceId) || $.NSSpeechSynthesizer.alloc.init;
    if (!synth || synth.isNil()) throw new Error("no synthesizer");
    var wpm = number("macos-voice-rate", 50, 1200) || voiceOverWpm;
    if (wpm > 0) synth.rate = wpm;
    var volume = number("macos-voice-volume", 10, 100), pitch = number("macos-voice-pitch", 0, 100);
    if (volume !== null) synth.volume = volume / 100;
    if (pitch !== null && pitch !== 50) {
        try { // the voice's own is 50 percent, and it goes from 4 below it to 15 above (VoiceList.MacPitch)
            var own = Number(ObjC.unwrap(synth.objectForPropertyError("pbas", null)));
            if (own > 0) synth.setObjectForPropertyError(own + (pitch - 50) / 50 * (pitch < 50 ? 4 : 15), "pbas", null);
        } catch (e) {}
    }
    if (!synth.startSpeakingString(text)) throw new Error("didn't speak");
    var until = $.NSDate.dateWithTimeIntervalSinceNow(60);
    delay(0.05);
    while (synth.isSpeaking && $.NSDate.date.compare(until) < 0) {
        $.NSRunLoop.currentRunLoop.runUntilDate($.NSDate.dateWithTimeIntervalSinceNow(0.1));
    }
    return "";
}
JS
}

# say TEXT: speaks it and returns when it's done (callers that shouldn't wait add &)
say() {
    local text="$*"
    [ -n "$text" ] || return 0
    if ! speaker_js | /usr/bin/osascript -l JavaScript - "$text" "${ACC:-/Applications/Hearthstone/Accessibility}" >/dev/null 2>&1; then
        /usr/bin/say "$text"
    fi
}
