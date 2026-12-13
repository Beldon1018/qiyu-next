//! Versioned application state, commands, events and incremental snapshots.
//!
//! Native shells own platform lifecycles, but they exchange the same
//! deterministic state machine through JSON. Commands are synchronous and
//! revision-checked; long-running work can reserve a cancellable command token.

use serde::{Deserialize, Serialize};

use crate::scene::IslandModule;

pub const APP_STATE_SCHEMA_VERSION: u32 = 1;
pub const APP_EVENT_LIMIT: usize = 64;
pub const APP_COMMAND_ID_LIMIT: usize = 128;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum AppRunState {
    #[default]
    Starting,
    Running,
    Suspended,
    Stopping,
    Stopped,
    Failed,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum ModuleLifecycle {
    #[default]
    Dormant,
    Active,
    Suspended,
    Disposed,
    Failed,
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum PresentationState {
    #[default]
    Collapsed,
    Expanding,
    Expanded,
    Collapsing,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ModuleRuntime {
    pub module: IslandModule,
    pub lifecycle: ModuleLifecycle,
    pub enabled: bool,
    pub activation_count: u64,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ActiveCommand {
    pub command_id: String,
    pub cancellable: bool,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppSnapshot {
    pub schema_version: u32,
    pub revision: u64,
    pub run_state: AppRunState,
    pub selected_module: IslandModule,
    pub presentation: PresentationState,
    pub keyboard_mode: bool,
    pub modules: Vec<ModuleRuntime>,
    pub active_command: Option<ActiveCommand>,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum CommandStatus {
    Applied,
    Rejected,
    Cancelled,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum AppErrorCode {
    InvalidSchema,
    InvalidRequest,
    RevisionMismatch,
    InvalidTransition,
    ModuleNotFound,
    ModuleDisabled,
    ModuleActive,
    CommandBusy,
    CommandNotFound,
    CancellationNotAllowed,
    PatchMismatch,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppCommandError {
    pub code: AppErrorCode,
    pub message: String,
}

impl AppCommandError {
    fn new(code: AppErrorCode, message: impl Into<String>) -> Self {
        Self {
            code,
            message: message.into(),
        }
    }
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "type", rename_all = "camelCase")]
pub enum AppCommand {
    Start,
    SelectModule {
        module: IslandModule,
    },
    SetModuleEnabled {
        module: IslandModule,
        enabled: bool,
    },
    DisposeModule {
        module: IslandModule,
    },
    SetKeyboardMode {
        enabled: bool,
    },
    RequestPresentation {
        expanded: bool,
    },
    CompletePresentation,
    Suspend,
    Resume,
    Shutdown,
    MarkFailed {
        message: String,
    },
    BeginAsync {
        command_id: String,
        cancellable: bool,
    },
    FinishAsync {
        command_id: String,
    },
    Cancel {
        target_command_id: String,
    },
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppCommandRequest {
    pub command_id: String,
    pub command: AppCommand,
    #[serde(default)]
    pub expected_revision: Option<u64>,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum AppEventKind {
    CommandApplied,
    RunStateChanged,
    ModuleLifecycleChanged,
    PresentationChanged,
    KeyboardModeChanged,
    CommandReserved,
    CommandFinished,
    CommandCancelled,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppEvent {
    pub sequence: u64,
    pub kind: AppEventKind,
    pub command_id: String,
    pub module: Option<IslandModule>,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppSnapshotChanges {
    #[serde(skip_serializing_if = "Option::is_none")]
    pub run_state: Option<AppRunState>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub selected_module: Option<IslandModule>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub presentation: Option<PresentationState>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub keyboard_mode: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub modules: Option<Vec<ModuleRuntime>>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub active_command: Option<Option<ActiveCommand>>,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppSnapshotPatch {
    pub base_revision: u64,
    pub revision: u64,
    pub changes: AppSnapshotChanges,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppCommandResponse {
    pub ok: bool,
    pub command_id: String,
    pub status: CommandStatus,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub error: Option<AppCommandError>,
    pub snapshot: AppSnapshot,
    pub events: Vec<AppEvent>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub patch: Option<AppSnapshotPatch>,
}

pub fn initial_app_snapshot() -> AppSnapshot {
    let modules = IslandModule::ALL
        .into_iter()
        .map(|module| ModuleRuntime {
            module,
            lifecycle: ModuleLifecycle::Dormant,
            enabled: true,
            activation_count: 0,
        })
        .collect();
    AppSnapshot {
        schema_version: APP_STATE_SCHEMA_VERSION,
        revision: 0,
        run_state: AppRunState::Starting,
        selected_module: IslandModule::Music,
        presentation: PresentationState::Collapsed,
        keyboard_mode: false,
        modules,
        active_command: None,
    }
}

pub fn apply_app_command(snapshot: &AppSnapshot, request: AppCommandRequest) -> AppCommandResponse {
    if snapshot.schema_version != APP_STATE_SCHEMA_VERSION {
        return rejected(
            snapshot,
            request.command_id,
            AppErrorCode::InvalidSchema,
            "unsupported app snapshot schema",
        );
    }
    if request.command_id.is_empty() || request.command_id.len() > APP_COMMAND_ID_LIMIT {
        return rejected(
            snapshot,
            request.command_id,
            AppErrorCode::InvalidRequest,
            "command id must be 1..=128 bytes",
        );
    }
    if request
        .expected_revision
        .is_some_and(|revision| revision != snapshot.revision)
    {
        return rejected(
            snapshot,
            request.command_id,
            AppErrorCode::RevisionMismatch,
            "snapshot revision does not match",
        );
    }

    let mut next = snapshot.clone();
    let command_id = request.command_id;
    let mut events = Vec::new();
    let result = match request.command {
        AppCommand::Start => start(&mut next, &command_id, &mut events),
        AppCommand::SelectModule { module } => {
            select_module(&mut next, module, &command_id, &mut events)
        }
        AppCommand::SetModuleEnabled { module, enabled } => {
            set_module_enabled(&mut next, module, enabled, &command_id, &mut events)
        }
        AppCommand::DisposeModule { module } => {
            dispose_module(&mut next, module, &command_id, &mut events)
        }
        AppCommand::SetKeyboardMode { enabled } => {
            set_keyboard_mode(&mut next, enabled, &command_id, &mut events)
        }
        AppCommand::RequestPresentation { expanded } => {
            request_presentation(&mut next, expanded, &command_id, &mut events)
        }
        AppCommand::CompletePresentation => {
            complete_presentation(&mut next, &command_id, &mut events)
        }
        AppCommand::Suspend => suspend(&mut next, &command_id, &mut events),
        AppCommand::Resume => resume(&mut next, &command_id, &mut events),
        AppCommand::Shutdown => shutdown(&mut next, &command_id, &mut events),
        AppCommand::MarkFailed { message } => {
            mark_failed(&mut next, message, &command_id, &mut events)
        }
        AppCommand::BeginAsync {
            command_id: target,
            cancellable,
        } => begin_async(&mut next, target, cancellable, &command_id, &mut events),
        AppCommand::FinishAsync { command_id: target } => {
            finish_async(&mut next, target, &command_id, &mut events)
        }
        AppCommand::Cancel { target_command_id } => {
            cancel(&mut next, target_command_id, &command_id, &mut events)
        }
    };

    match result {
        Ok(status) => {
            if status != CommandStatus::Rejected {
                next.revision = snapshot.revision.saturating_add(1);
                events.push(AppEvent {
                    sequence: next.revision,
                    kind: AppEventKind::CommandApplied,
                    command_id: command_id.clone(),
                    module: None,
                });
            }
            trim_events(&mut events);
            let patch = if next.revision > snapshot.revision {
                Some(diff_snapshots(snapshot, &next))
            } else {
                None
            };
            AppCommandResponse {
                ok: status != CommandStatus::Rejected,
                command_id,
                status,
                error: None,
                snapshot: next,
                events,
                patch,
            }
        }
        Err(error) => rejected_with_error(snapshot, command_id, error),
    }
}

pub fn apply_app_snapshot_patch(
    snapshot: &AppSnapshot,
    patch: &AppSnapshotPatch,
) -> Result<AppSnapshot, AppCommandError> {
    if snapshot.schema_version != APP_STATE_SCHEMA_VERSION {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidSchema,
            "unsupported app snapshot schema",
        ));
    }
    if patch.base_revision != snapshot.revision || patch.revision != snapshot.revision + 1 {
        return Err(AppCommandError::new(
            AppErrorCode::PatchMismatch,
            "patch revision is not contiguous",
        ));
    }
    let mut next = snapshot.clone();
    next.revision = patch.revision;
    if let Some(value) = patch.changes.run_state {
        next.run_state = value;
    }
    if let Some(value) = patch.changes.selected_module {
        if !next
            .modules
            .iter()
            .any(|item| item.module == value && item.enabled)
        {
            return Err(AppCommandError::new(
                AppErrorCode::ModuleNotFound,
                "selected module is unavailable",
            ));
        }
        next.selected_module = value;
    }
    if let Some(value) = patch.changes.presentation {
        next.presentation = value;
    }
    if let Some(value) = patch.changes.keyboard_mode {
        next.keyboard_mode = value;
    }
    if let Some(value) = patch.changes.modules.clone() {
        if value.len() != IslandModule::ALL.len()
            || IslandModule::ALL
                .iter()
                .any(|module| !value.iter().any(|item| item.module == *module))
        {
            return Err(AppCommandError::new(
                AppErrorCode::InvalidRequest,
                "patch modules are incomplete",
            ));
        }
        next.modules = value;
    }
    if let Some(value) = patch.changes.active_command.clone() {
        next.active_command = value;
    }
    Ok(next)
}

fn start(
    snapshot: &mut AppSnapshot,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    if snapshot.run_state != AppRunState::Starting {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidTransition,
            "start requires the starting state",
        ));
    }
    snapshot.run_state = AppRunState::Running;
    snapshot.selected_module = first_enabled(snapshot)?;
    for item in &mut snapshot.modules {
        item.lifecycle = if item.module == snapshot.selected_module && item.enabled {
            item.activation_count = item.activation_count.saturating_add(1);
            ModuleLifecycle::Active
        } else if item.enabled {
            ModuleLifecycle::Suspended
        } else {
            ModuleLifecycle::Dormant
        };
    }
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::RunStateChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn select_module(
    snapshot: &mut AppSnapshot,
    module: IslandModule,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    let target = runtime(snapshot, module)?;
    if !target.enabled || target.lifecycle == ModuleLifecycle::Disposed {
        return Err(AppCommandError::new(
            AppErrorCode::ModuleDisabled,
            "module is disabled",
        ));
    }
    if snapshot.active_command.is_some() {
        return Err(AppCommandError::new(
            AppErrorCode::CommandBusy,
            "an async command is active",
        ));
    }
    if snapshot.selected_module == module {
        return Ok(CommandStatus::Applied);
    }
    if let Some(previous) = snapshot
        .modules
        .iter_mut()
        .find(|item| item.module == snapshot.selected_module)
    {
        if previous.lifecycle == ModuleLifecycle::Active {
            previous.lifecycle = ModuleLifecycle::Suspended;
        }
    }
    let selected = module;
    let target = runtime_mut(snapshot, selected)?;
    target.lifecycle = ModuleLifecycle::Active;
    target.activation_count = target.activation_count.saturating_add(1);
    snapshot.selected_module = selected;
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::ModuleLifecycleChanged,
        command_id: command_id.to_string(),
        module: Some(selected),
    });
    Ok(CommandStatus::Applied)
}

fn set_module_enabled(
    snapshot: &mut AppSnapshot,
    module: IslandModule,
    enabled: bool,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    let runtime = runtime(snapshot, module)?;
    if !enabled && runtime.lifecycle == ModuleLifecycle::Active {
        return Err(AppCommandError::new(
            AppErrorCode::ModuleActive,
            "select another module before disabling the active module",
        ));
    }
    if enabled && snapshot.modules.iter().filter(|item| item.enabled).count() == 0 {
        // This branch cannot occur because we are enabling one item.
    }
    let runtime = runtime_mut(snapshot, module)?;
    runtime.enabled = enabled;
    if enabled {
        if runtime.lifecycle == ModuleLifecycle::Dormant
            || runtime.lifecycle == ModuleLifecycle::Disposed
        {
            runtime.lifecycle = ModuleLifecycle::Suspended;
        }
    } else if runtime.lifecycle != ModuleLifecycle::Disposed {
        runtime.lifecycle = ModuleLifecycle::Dormant;
    }
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::ModuleLifecycleChanged,
        command_id: command_id.to_string(),
        module: Some(module),
    });
    Ok(CommandStatus::Applied)
}

fn dispose_module(
    snapshot: &mut AppSnapshot,
    module: IslandModule,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    if module == snapshot.selected_module {
        return Err(AppCommandError::new(
            AppErrorCode::ModuleActive,
            "cannot dispose the selected module",
        ));
    }
    let runtime = runtime_mut(snapshot, module)?;
    runtime.lifecycle = ModuleLifecycle::Disposed;
    runtime.enabled = false;
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::ModuleLifecycleChanged,
        command_id: command_id.to_string(),
        module: Some(module),
    });
    Ok(CommandStatus::Applied)
}

fn set_keyboard_mode(
    snapshot: &mut AppSnapshot,
    enabled: bool,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    snapshot.keyboard_mode = enabled;
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::KeyboardModeChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn request_presentation(
    snapshot: &mut AppSnapshot,
    expanded: bool,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    snapshot.presentation = if expanded {
        PresentationState::Expanding
    } else {
        PresentationState::Collapsing
    };
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::PresentationChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn complete_presentation(
    snapshot: &mut AppSnapshot,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    snapshot.presentation = match snapshot.presentation {
        PresentationState::Expanding => PresentationState::Expanded,
        PresentationState::Collapsing => PresentationState::Collapsed,
        PresentationState::Collapsed | PresentationState::Expanded => {
            return Err(AppCommandError::new(
                AppErrorCode::InvalidTransition,
                "no presentation transition is active",
            ));
        }
    };
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::PresentationChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn suspend(
    snapshot: &mut AppSnapshot,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    snapshot.run_state = AppRunState::Suspended;
    for item in &mut snapshot.modules {
        if item.lifecycle == ModuleLifecycle::Active {
            item.lifecycle = ModuleLifecycle::Suspended;
        }
    }
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::RunStateChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn resume(
    snapshot: &mut AppSnapshot,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    if snapshot.run_state != AppRunState::Suspended {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidTransition,
            "resume requires a suspended state",
        ));
    }
    snapshot.run_state = AppRunState::Running;
    let selected = runtime_mut(snapshot, snapshot.selected_module)?;
    selected.lifecycle = ModuleLifecycle::Active;
    selected.activation_count = selected.activation_count.saturating_add(1);
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::RunStateChanged,
        command_id: command_id.to_string(),
        module: Some(snapshot.selected_module),
    });
    Ok(CommandStatus::Applied)
}

fn shutdown(
    snapshot: &mut AppSnapshot,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    if matches!(
        snapshot.run_state,
        AppRunState::Stopped | AppRunState::Stopping
    ) {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidTransition,
            "application is already shutting down",
        ));
    }
    snapshot.run_state = AppRunState::Stopped;
    snapshot.active_command = None;
    for item in &mut snapshot.modules {
        item.lifecycle = ModuleLifecycle::Disposed;
    }
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::RunStateChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn mark_failed(
    snapshot: &mut AppSnapshot,
    message: String,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    if message.trim().is_empty() {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidRequest,
            "failure message cannot be empty",
        ));
    }
    snapshot.run_state = AppRunState::Failed;
    snapshot.active_command = None;
    if let Some(active) = snapshot
        .modules
        .iter_mut()
        .find(|item| item.lifecycle == ModuleLifecycle::Active)
    {
        active.lifecycle = ModuleLifecycle::Failed;
    }
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::RunStateChanged,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn begin_async(
    snapshot: &mut AppSnapshot,
    target: String,
    cancellable: bool,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    require_running(snapshot)?;
    if target.is_empty() || target.len() > APP_COMMAND_ID_LIMIT {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidRequest,
            "async command id must be 1..=128 bytes",
        ));
    }
    if snapshot.active_command.is_some() {
        return Err(AppCommandError::new(
            AppErrorCode::CommandBusy,
            "an async command is already active",
        ));
    }
    snapshot.active_command = Some(ActiveCommand {
        command_id: target,
        cancellable,
    });
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::CommandReserved,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn finish_async(
    snapshot: &mut AppSnapshot,
    target: String,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    let active = snapshot.active_command.as_ref().ok_or_else(|| {
        AppCommandError::new(AppErrorCode::CommandNotFound, "no async command is active")
    })?;
    if active.command_id != target {
        return Err(AppCommandError::new(
            AppErrorCode::CommandNotFound,
            "async command id does not match",
        ));
    }
    snapshot.active_command = None;
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::CommandFinished,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Applied)
}

fn cancel(
    snapshot: &mut AppSnapshot,
    target: String,
    command_id: &str,
    events: &mut Vec<AppEvent>,
) -> Result<CommandStatus, AppCommandError> {
    let active = snapshot.active_command.as_ref().ok_or_else(|| {
        AppCommandError::new(AppErrorCode::CommandNotFound, "no async command is active")
    })?;
    if active.command_id != target {
        return Err(AppCommandError::new(
            AppErrorCode::CommandNotFound,
            "async command id does not match",
        ));
    }
    if !active.cancellable {
        return Err(AppCommandError::new(
            AppErrorCode::CancellationNotAllowed,
            "async command is not cancellable",
        ));
    }
    snapshot.active_command = None;
    events.push(AppEvent {
        sequence: snapshot.revision + 1,
        kind: AppEventKind::CommandCancelled,
        command_id: command_id.to_string(),
        module: None,
    });
    Ok(CommandStatus::Cancelled)
}

fn require_running(snapshot: &AppSnapshot) -> Result<(), AppCommandError> {
    if snapshot.run_state != AppRunState::Running {
        return Err(AppCommandError::new(
            AppErrorCode::InvalidTransition,
            "command requires a running application",
        ));
    }
    Ok(())
}

fn first_enabled(snapshot: &AppSnapshot) -> Result<IslandModule, AppCommandError> {
    snapshot
        .modules
        .iter()
        .find(|item| item.enabled)
        .map(|item| item.module)
        .ok_or_else(|| AppCommandError::new(AppErrorCode::ModuleNotFound, "no module is enabled"))
}

fn runtime(
    snapshot: &AppSnapshot,
    module: IslandModule,
) -> Result<&ModuleRuntime, AppCommandError> {
    snapshot
        .modules
        .iter()
        .find(|item| item.module == module)
        .ok_or_else(|| AppCommandError::new(AppErrorCode::ModuleNotFound, "module is missing"))
}

fn runtime_mut(
    snapshot: &mut AppSnapshot,
    module: IslandModule,
) -> Result<&mut ModuleRuntime, AppCommandError> {
    snapshot
        .modules
        .iter_mut()
        .find(|item| item.module == module)
        .ok_or_else(|| AppCommandError::new(AppErrorCode::ModuleNotFound, "module is missing"))
}

fn rejected(
    snapshot: &AppSnapshot,
    command_id: String,
    code: AppErrorCode,
    message: &str,
) -> AppCommandResponse {
    rejected_with_error(snapshot, command_id, AppCommandError::new(code, message))
}

fn rejected_with_error(
    snapshot: &AppSnapshot,
    command_id: String,
    error: AppCommandError,
) -> AppCommandResponse {
    AppCommandResponse {
        ok: false,
        command_id,
        status: CommandStatus::Rejected,
        error: Some(error),
        snapshot: snapshot.clone(),
        events: Vec::new(),
        patch: None,
    }
}

fn trim_events(events: &mut Vec<AppEvent>) {
    if events.len() > APP_EVENT_LIMIT {
        let excess = events.len() - APP_EVENT_LIMIT;
        events.drain(0..excess);
    }
}

fn diff_snapshots(before: &AppSnapshot, after: &AppSnapshot) -> AppSnapshotPatch {
    AppSnapshotPatch {
        base_revision: before.revision,
        revision: after.revision,
        changes: AppSnapshotChanges {
            run_state: (before.run_state != after.run_state).then_some(after.run_state),
            selected_module: (before.selected_module != after.selected_module)
                .then_some(after.selected_module),
            presentation: (before.presentation != after.presentation).then_some(after.presentation),
            keyboard_mode: (before.keyboard_mode != after.keyboard_mode)
                .then_some(after.keyboard_mode),
            modules: (before.modules != after.modules).then_some(after.modules.clone()),
            active_command: (before.active_command != after.active_command)
                .then_some(after.active_command.clone()),
        },
    }
}

pub fn app_command_json(snapshot_json: &str, request_json: &str) -> String {
    let snapshot = match serde_json::from_str::<AppSnapshot>(snapshot_json) {
        Ok(value) => value,
        Err(error) => {
            return serde_json::json!({
                "ok": false,
                "status": CommandStatus::Rejected,
                "commandId": "",
                "error": {
                    "code": AppErrorCode::InvalidSchema,
                    "message": format!("snapshot: {error}")
                },
                "snapshot": initial_app_snapshot(),
                "events": []
            })
            .to_string();
        }
    };
    let request = match serde_json::from_str::<AppCommandRequest>(request_json) {
        Ok(value) => value,
        Err(error) => {
            return serde_json::json!({
                "ok": false,
                "status": CommandStatus::Rejected,
                "commandId": "",
                "error": {
                    "code": AppErrorCode::InvalidRequest,
                    "message": format!("request: {error}")
                },
                "snapshot": snapshot,
                "events": []
            })
            .to_string();
        }
    };
    serde_json::to_string(&apply_app_command(&snapshot, request))
        .expect("app command response serialization cannot fail")
}

#[cfg(test)]
mod tests {
    use super::*;

    fn request(id: &str, command: AppCommand) -> AppCommandRequest {
        AppCommandRequest {
            command_id: id.to_string(),
            command,
            expected_revision: None,
        }
    }

    fn started() -> AppSnapshot {
        let initial = initial_app_snapshot();
        let response = apply_app_command(&initial, request("start", AppCommand::Start));
        assert!(response.ok);
        response.snapshot
    }

    #[test]
    fn start_select_and_suspend_follow_module_lifecycle() {
        let snapshot = started();
        assert_eq!(snapshot.run_state, AppRunState::Running);
        assert_eq!(snapshot.revision, 1);
        assert!(snapshot
            .modules
            .iter()
            .any(|item| item.module == IslandModule::Music
                && item.lifecycle == ModuleLifecycle::Active));

        let selected = apply_app_command(
            &snapshot,
            request(
                "select",
                AppCommand::SelectModule {
                    module: IslandModule::Focus,
                },
            ),
        );
        assert!(selected.ok);
        assert_eq!(selected.snapshot.selected_module, IslandModule::Focus);
        assert!(selected.snapshot.modules.iter().any(|item| {
            item.module == IslandModule::Focus
                && item.lifecycle == ModuleLifecycle::Active
                && item.activation_count == 1
        }));

        let suspended =
            apply_app_command(&selected.snapshot, request("suspend", AppCommand::Suspend));
        assert!(suspended.ok);
        assert_eq!(suspended.snapshot.run_state, AppRunState::Suspended);
        assert!(suspended
            .snapshot
            .modules
            .iter()
            .all(|item| item.lifecycle != ModuleLifecycle::Active));

        let resumed = apply_app_command(&suspended.snapshot, request("resume", AppCommand::Resume));
        assert!(resumed.ok);
        assert_eq!(resumed.snapshot.run_state, AppRunState::Running);
    }

    #[test]
    fn revision_and_invalid_transitions_are_rejected_without_mutation() {
        let snapshot = started();
        let mismatch = AppCommandRequest {
            command_id: "stale".into(),
            command: AppCommand::Shutdown,
            expected_revision: Some(0),
        };
        let response = apply_app_command(&snapshot, mismatch);
        assert_eq!(response.status, CommandStatus::Rejected);
        assert_eq!(response.error.unwrap().code, AppErrorCode::RevisionMismatch);
        assert_eq!(response.snapshot.revision, snapshot.revision);

        let shutdown = apply_app_command(&snapshot, request("shutdown", AppCommand::Shutdown));
        assert!(shutdown.ok);
        let second = apply_app_command(
            &shutdown.snapshot,
            request("shutdown-again", AppCommand::Shutdown),
        );
        assert_eq!(second.status, CommandStatus::Rejected);
    }

    #[test]
    fn cancellable_async_command_can_be_cancelled() {
        let snapshot = started();
        let begin = apply_app_command(
            &snapshot,
            request(
                "begin",
                AppCommand::BeginAsync {
                    command_id: "network-1".into(),
                    cancellable: true,
                },
            ),
        );
        assert!(begin.ok);
        assert_eq!(
            begin.snapshot.active_command.as_ref().unwrap().command_id,
            "network-1"
        );

        let cancel = apply_app_command(
            &begin.snapshot,
            request(
                "cancel",
                AppCommand::Cancel {
                    target_command_id: "network-1".into(),
                },
            ),
        );
        assert_eq!(cancel.status, CommandStatus::Cancelled);
        assert!(cancel.snapshot.active_command.is_none());
        assert!(cancel
            .events
            .iter()
            .any(|event| event.kind == AppEventKind::CommandCancelled));
    }

    #[test]
    fn incremental_patch_round_trips_and_rejects_gaps() {
        let snapshot = started();
        let selected = apply_app_command(
            &snapshot,
            request(
                "select",
                AppCommand::SelectModule {
                    module: IslandModule::Today,
                },
            ),
        );
        let patch = selected.patch.unwrap();
        let restored = apply_app_snapshot_patch(&snapshot, &patch).unwrap();
        assert_eq!(restored, selected.snapshot);

        let mut stale = patch;
        stale.base_revision = 0;
        assert_eq!(
            apply_app_snapshot_patch(&selected.snapshot, &stale)
                .unwrap_err()
                .code,
            AppErrorCode::PatchMismatch
        );
    }

    #[test]
    fn presentation_state_is_explicit_and_retargetable() {
        let snapshot = started();
        let expanding = apply_app_command(
            &snapshot,
            request("expand", AppCommand::RequestPresentation { expanded: true }),
        );
        assert_eq!(
            expanding.snapshot.presentation,
            PresentationState::Expanding
        );
        let collapsed = apply_app_command(
            &expanding.snapshot,
            request(
                "collapse",
                AppCommand::RequestPresentation { expanded: false },
            ),
        );
        assert_eq!(
            collapsed.snapshot.presentation,
            PresentationState::Collapsing
        );
        let complete = apply_app_command(
            &collapsed.snapshot,
            request("complete", AppCommand::CompletePresentation),
        );
        assert_eq!(complete.snapshot.presentation, PresentationState::Collapsed);
    }

    #[test]
    fn command_json_reports_structured_errors() {
        let snapshot = serde_json::to_string(&initial_app_snapshot()).unwrap();
        let response = app_command_json(&snapshot, "not-json");
        let value: serde_json::Value = serde_json::from_str(&response).unwrap();
        assert_eq!(value["ok"], false);
        assert_eq!(value["error"]["code"], "invalidRequest");
    }

    #[test]
    fn deterministic_command_fuzz_keeps_revisions_and_schema_monotonic() {
        let modules = IslandModule::ALL;
        let mut snapshot = started();
        let mut seed = 0x51_7a_91_u64;
        for index in 0..1_000_u32 {
            seed = seed.wrapping_mul(6_364_136_223_846_793_005).wrapping_add(1);
            let module = modules[(seed as usize) % modules.len()];
            let command = match seed % 8 {
                0 => AppCommand::SelectModule { module },
                1 => AppCommand::SetModuleEnabled {
                    module,
                    enabled: seed & 1 == 0,
                },
                2 => AppCommand::SetKeyboardMode {
                    enabled: seed & 2 == 0,
                },
                3 => AppCommand::RequestPresentation {
                    expanded: seed & 4 == 0,
                },
                4 => AppCommand::CompletePresentation,
                5 => AppCommand::Suspend,
                6 => AppCommand::Resume,
                _ => AppCommand::Start,
            };
            let request = AppCommandRequest {
                command_id: format!("fuzz-{index}-{seed}"),
                command,
                expected_revision: if seed & 8 == 0 {
                    Some(snapshot.revision)
                } else {
                    None
                },
            };
            let previous_revision = snapshot.revision;
            let response = apply_app_command(&snapshot, request);
            assert_eq!(response.snapshot.schema_version, APP_STATE_SCHEMA_VERSION);
            if response.ok {
                assert!(response.snapshot.revision >= previous_revision);
            } else {
                assert_eq!(response.snapshot.revision, previous_revision);
            }
            snapshot = response.snapshot;
        }
    }
}
