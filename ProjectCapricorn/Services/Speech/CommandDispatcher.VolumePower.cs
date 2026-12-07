using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private bool TryHandleVolumeCommand(string cmd, out bool result)
    {
        result = false;
        try
        {
            if (MuteAliases.Contains(cmd))
            {
                _volume.SetMute(true);
                result = NotifyVolumeSuccess(CapriPhrases.VolumeMuted, "MUTED");
                return true;
            }
            if (UnmuteAliases.Contains(cmd))
            {
                _volume.SetMute(false);
                result = NotifyVolumeSuccess(CapriPhrases.VolumeUnmuted(_volume.GetVolumePercent()), "UNMUTED");
                return true;
            }
            if (VolumeUpExactAliases.Contains(cmd))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeLevel(_volume.ChangeVolume(DefaultVolumeStep)), "UP");
                return true;
            }
            if (VolumeDownExactAliases.Contains(cmd))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeLevel(_volume.ChangeVolume(-DefaultVolumeStep)), "DOWN");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeUpPrefixes, out int upDelta))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeIncreased(_volume.ChangeVolume(upDelta)), "UP");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeDownPrefixes, out int downDelta))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeDecreased(_volume.ChangeVolume(-downDelta)), "DOWN");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeSetPrefixes, out int target))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeSet(_volume.SetVolume(target)), "SET");
                return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.VolumeFailed, "[CMD::VOLUME]", "FAILED", 3);
            result = false;
            return true;
        }
        return false;
    }

    private bool NotifyVolumeSuccess(string phrase, string statusTag)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(phrase, "[CMD::VOLUME]", statusTag, 3);
        return true;
    }

    private static bool TryMatchVolumePercentPrefix(string cmd, string[] prefixes, out int percent)
    {
        string? arg = ExtractPrefixArgument(cmd, prefixes, StringComparison.Ordinal);
        if (arg != null && SystemVolumeService.TryParsePercent(arg, out percent)) return true;
        percent = 0;
        return false;
    }

    private bool TryHandlePowerCommand(string cmd, out bool result)
    {
        result = false;
        string? arg = cmd is "питание" or "power"
            ? string.Empty
            : ExtractPrefixArgument(cmd, PowerPrefixes, StringComparison.Ordinal, allowEmpty: true);

        if (arg == null) return false;

        try
        {
            switch (arg)
            {
                case "выключить" or "выключи" or "выключение" or "shutdown" or "off":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerShutdown, "[CMD::POWER]", "SHUTDOWN", 3);
                    ExecutePowerAction(SystemPowerAction.Shutdown, _power.Shutdown);
                    result = true;
                    return true;

                case "перезагрузить" or "перезагрузи" or "перезагрузка" or "ребут" or "restart" or "reboot":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerRestart, "[CMD::POWER]", "RESTART", 3);
                    ExecutePowerAction(SystemPowerAction.Restart, _power.Restart);
                    result = true;
                    return true;

                case "блокировать" or "заблокировать" or "блокировка" or "заблокируй" or "блок" or "lock":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerLock, "[CMD::POWER]", "LOCK", 3);
                    ExecutePowerAction(SystemPowerAction.Lock, () => _power.Lock());
                    result = true;
                    return true;

                default:
                    _sound?.Play(SoundEffect.CmdError);
                    _bubble.Show(CapriPhrases.PowerInvalid, "[CMD::POWER]", "INVALID", 4);
                    return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PowerFailed, "[CMD::POWER]", "FAILED", 3);
            return true;
        }
    }

    private void ExecutePowerAction(SystemPowerAction action, Action operation)
    {
        if (_executePowerWithAnimation != null) _executePowerWithAnimation(action, operation);
        else operation();
    }
}
