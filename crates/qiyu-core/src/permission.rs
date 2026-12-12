/// Stable capability status shared by macOS and Windows permission adapters.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u32)]
pub enum PermissionStatus {
    NotDetermined = 0,
    Authorized = 1,
    Denied = 2,
    Restricted = 3,
}

impl PermissionStatus {
    pub const fn from_code(value: u32) -> Self {
        match value {
            1 => Self::Authorized,
            2 => Self::Denied,
            3 => Self::Restricted,
            _ => Self::NotDetermined,
        }
    }
}

/// The only UI actions allowed by the shared permission policy.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
#[repr(u32)]
pub enum PermissionAction {
    None = 0,
    Request = 1,
    OpenSettings = 2,
}

/// Decides whether a feature may prompt or should direct the user to settings.
///
/// This function never performs I/O. Native shells persist `request_attempted`
/// and pass `user_initiated = false` during startup, which guarantees that
/// launch-time checks cannot produce a permission prompt.
pub fn permission_action(
    status: PermissionStatus,
    request_attempted: bool,
    can_request: bool,
    user_initiated: bool,
) -> PermissionAction {
    if !user_initiated || status == PermissionStatus::Restricted {
        return PermissionAction::None;
    }
    match status {
        PermissionStatus::Authorized => PermissionAction::None,
        PermissionStatus::Denied => PermissionAction::OpenSettings,
        PermissionStatus::NotDetermined if !request_attempted && can_request => {
            PermissionAction::Request
        }
        PermissionStatus::NotDetermined => PermissionAction::OpenSettings,
        PermissionStatus::Restricted => PermissionAction::None,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn startup_checks_never_request_or_open_settings() {
        for status in [
            PermissionStatus::NotDetermined,
            PermissionStatus::Authorized,
            PermissionStatus::Denied,
            PermissionStatus::Restricted,
        ] {
            assert_eq!(
                permission_action(status, false, true, false),
                PermissionAction::None
            );
        }
    }

    #[test]
    fn explicit_not_determined_request_happens_once() {
        assert_eq!(
            permission_action(PermissionStatus::NotDetermined, false, true, true),
            PermissionAction::Request
        );
        assert_eq!(
            permission_action(PermissionStatus::NotDetermined, true, true, true),
            PermissionAction::OpenSettings
        );
    }

    #[test]
    fn denied_or_non_promptable_capabilities_open_settings() {
        assert_eq!(
            permission_action(PermissionStatus::Denied, false, true, true),
            PermissionAction::OpenSettings
        );
        assert_eq!(
            permission_action(PermissionStatus::NotDetermined, false, false, true),
            PermissionAction::OpenSettings
        );
    }

    #[test]
    fn authorized_and_restricted_capabilities_have_no_action() {
        assert_eq!(
            permission_action(PermissionStatus::Authorized, false, true, true),
            PermissionAction::None
        );
        assert_eq!(
            permission_action(PermissionStatus::Restricted, false, true, true),
            PermissionAction::None
        );
    }
}
