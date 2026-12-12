import AudioToolbox
import CoreAudio
import Foundation

struct QiyuSystemAudioState: Equatable {
    let volume: Double
    let muted: Bool
}

final class SystemAudioManager {
    private var cachedDevice = AudioDeviceID(0)

    func state() -> QiyuSystemAudioState? {
        guard let device = outputDevice() else { return nil }
        guard let volume = masterVolume(device) ?? channelVolume(device) else {
            return nil
        }
        return QiyuSystemAudioState(
            volume: Double(volume),
            muted: muteState(device) ?? false
        )
    }

    @discardableResult
    func setVolume(_ value: Double) -> Bool {
        guard let device = outputDevice() else { return false }
        let scalar = Float(min(1, max(0, value)))
        if setFloatProperty(
            device: device,
            selector: kAudioDevicePropertyVolumeScalar,
            scope: kAudioObjectPropertyScopeOutput,
            element: kAudioObjectPropertyElementMain,
            value: scalar
        ) {
            return true
        }
        var changed = false
        for channel: UInt32 in [1, 2] {
            changed = setFloatProperty(
                device: device,
                selector: kAudioDevicePropertyVolumeScalar,
                scope: kAudioObjectPropertyScopeOutput,
                element: channel,
                value: scalar
            ) || changed
        }
        return changed
    }

    @discardableResult
    func toggleMute() -> Bool {
        guard let device = outputDevice(), let muted = muteState(device) else {
            return false
        }
        return setMute(!muted, device: device)
    }

    @discardableResult
    func setMuted(_ muted: Bool) -> Bool {
        guard let device = outputDevice() else { return false }
        return setMute(muted, device: device)
    }

    private func outputDevice() -> AudioDeviceID? {
        if cachedDevice != 0, propertyExists(device: cachedDevice, selector: kAudioDevicePropertyVolumeScalar) {
            return cachedDevice
        }
        var device = AudioDeviceID(0)
        var size = UInt32(MemoryLayout<AudioDeviceID>.size)
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        let status = AudioObjectGetPropertyData(
            AudioObjectID(kAudioObjectSystemObject),
            &address,
            0,
            nil,
            &size,
            &device
        )
        guard status == noErr, device != 0 else { return nil }
        cachedDevice = device
        return device
    }

    private func masterVolume(_ device: AudioDeviceID) -> Float? {
        getFloatProperty(
            device: device,
            selector: kAudioDevicePropertyVolumeScalar,
            scope: kAudioObjectPropertyScopeOutput,
            element: kAudioObjectPropertyElementMain
        )
    }

    private func channelVolume(_ device: AudioDeviceID) -> Float? {
        let values = [1, 2].compactMap { channel in
            getFloatProperty(
                device: device,
                selector: kAudioDevicePropertyVolumeScalar,
                scope: kAudioObjectPropertyScopeOutput,
                element: UInt32(channel)
            )
        }
        guard !values.isEmpty else { return nil }
        return values.reduce(0, +) / Float(values.count)
    }

    private func muteState(_ device: AudioDeviceID) -> Bool? {
        if let value = getUIntProperty(
            device: device,
            selector: kAudioDevicePropertyMute,
            scope: kAudioObjectPropertyScopeOutput,
            element: kAudioObjectPropertyElementMain
        ) {
            return value != 0
        }
        return getUIntProperty(
            device: device,
            selector: kAudioDevicePropertyMute,
            scope: kAudioObjectPropertyScopeOutput,
            element: 1
        ).map { $0 != 0 }
    }

    private func setMute(_ muted: Bool, device: AudioDeviceID) -> Bool {
        let value = UInt32(muted ? 1 : 0)
        if setUIntProperty(
            device: device,
            selector: kAudioDevicePropertyMute,
            scope: kAudioObjectPropertyScopeOutput,
            element: kAudioObjectPropertyElementMain,
            value: value
        ) {
            return true
        }
        return setUIntProperty(
            device: device,
            selector: kAudioDevicePropertyMute,
            scope: kAudioObjectPropertyScopeOutput,
            element: 1,
            value: value
        )
    }

    private func propertyExists(device: AudioDeviceID, selector: AudioObjectPropertySelector) -> Bool {
        var address = AudioObjectPropertyAddress(
            mSelector: selector,
            mScope: kAudioObjectPropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        return AudioObjectHasProperty(device, &address)
    }

    private func getFloatProperty(
        device: AudioDeviceID,
        selector: AudioObjectPropertySelector,
        scope: AudioObjectPropertyScope,
        element: AudioObjectPropertyElement
    ) -> Float? {
        var address = AudioObjectPropertyAddress(
            mSelector: selector,
            mScope: scope,
            mElement: element
        )
        var value: Float32 = 0
        var size = UInt32(MemoryLayout<Float32>.size)
        let status = AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value)
        return status == noErr ? value : nil
    }

    private func getUIntProperty(
        device: AudioDeviceID,
        selector: AudioObjectPropertySelector,
        scope: AudioObjectPropertyScope,
        element: AudioObjectPropertyElement
    ) -> UInt32? {
        var address = AudioObjectPropertyAddress(
            mSelector: selector,
            mScope: scope,
            mElement: element
        )
        var value: UInt32 = 0
        var size = UInt32(MemoryLayout<UInt32>.size)
        let status = AudioObjectGetPropertyData(device, &address, 0, nil, &size, &value)
        return status == noErr ? value : nil
    }

    private func setFloatProperty(
        device: AudioDeviceID,
        selector: AudioObjectPropertySelector,
        scope: AudioObjectPropertyScope,
        element: AudioObjectPropertyElement,
        value: Float32
    ) -> Bool {
        var address = AudioObjectPropertyAddress(
            mSelector: selector,
            mScope: scope,
            mElement: element
        )
        var mutableValue = value
        let size = UInt32(MemoryLayout<Float32>.size)
        return AudioObjectSetPropertyData(device, &address, 0, nil, size, &mutableValue) == noErr
    }

    private func setUIntProperty(
        device: AudioDeviceID,
        selector: AudioObjectPropertySelector,
        scope: AudioObjectPropertyScope,
        element: AudioObjectPropertyElement,
        value: UInt32
    ) -> Bool {
        var address = AudioObjectPropertyAddress(
            mSelector: selector,
            mScope: scope,
            mElement: element
        )
        var mutableValue = value
        let size = UInt32(MemoryLayout<UInt32>.size)
        return AudioObjectSetPropertyData(device, &address, 0, nil, size, &mutableValue) == noErr
    }
}
