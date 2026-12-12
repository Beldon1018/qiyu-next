use serde::{Deserialize, Serialize};

use crate::scene::IslandModule;

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ModulePreference {
    pub module: IslandModule,
    #[serde(default = "enabled_by_default")]
    pub enabled: bool,
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct ModulePreferences {
    pub modules: Vec<ModulePreference>,
}

impl Default for ModulePreferences {
    fn default() -> Self {
        Self {
            modules: IslandModule::ALL
                .iter()
                .copied()
                .map(|module| ModulePreference {
                    module,
                    enabled: true,
                })
                .collect(),
        }
    }
}

impl ModulePreferences {
    /// Removes duplicates, appends modules missing from older settings, and
    /// guarantees that keyboard navigation always has at least one destination.
    pub fn normalized(&self) -> Self {
        let mut modules = Vec::with_capacity(IslandModule::ALL.len());
        for preference in &self.modules {
            if modules
                .iter()
                .any(|item: &ModulePreference| item.module == preference.module)
            {
                continue;
            }
            modules.push(preference.clone());
        }
        for module in IslandModule::ALL {
            if !modules.iter().any(|item| item.module == module) {
                modules.push(ModulePreference {
                    module,
                    enabled: true,
                });
            }
        }
        if modules.iter().all(|item| !item.enabled) {
            modules[0].enabled = true;
        }
        Self { modules }
    }

    pub fn visible_modules(&self) -> Vec<IslandModule> {
        let normalized = self.normalized();
        let visible: Vec<_> = normalized
            .modules
            .iter()
            .filter(|item| item.enabled)
            .map(|item| item.module)
            .collect();
        if visible.is_empty() {
            vec![IslandModule::Music]
        } else {
            visible
        }
    }

    pub fn selected_module(&self, requested: IslandModule) -> IslandModule {
        let visible = self.visible_modules();
        if visible.contains(&requested) {
            requested
        } else {
            visible[0]
        }
    }

    pub fn is_enabled(&self, module: IslandModule) -> bool {
        self.normalized()
            .modules
            .iter()
            .any(|item| item.module == module && item.enabled)
    }

    pub fn set_enabled(&mut self, module: IslandModule, enabled: bool) {
        let mut normalized = self.normalized();
        if let Some(item) = normalized
            .modules
            .iter_mut()
            .find(|item| item.module == module)
        {
            item.enabled = enabled;
        }
        *self = normalized.normalized();
    }
}

pub const fn module_key(module: IslandModule) -> &'static str {
    match module {
        IslandModule::Music => "music",
        IslandModule::Focus => "focus",
        IslandModule::Tasks => "tasks",
        IslandModule::Today => "today",
        IslandModule::Shelf => "shelf",
        IslandModule::Mail => "mail",
    }
}

fn enabled_by_default() -> bool {
    true
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn normalization_restores_missing_modules_and_keeps_one_enabled() {
        let preferences = ModulePreferences {
            modules: IslandModule::ALL
                .iter()
                .rev()
                .copied()
                .map(|module| ModulePreference {
                    module,
                    enabled: false,
                })
                .collect(),
        };
        let normalized = preferences.normalized();
        assert_eq!(normalized.modules.len(), IslandModule::ALL.len());
        assert_eq!(normalized.modules[0].module, IslandModule::Mail);
        assert_eq!(normalized.visible_modules(), vec![IslandModule::Mail]);
    }

    #[test]
    fn visible_order_is_preserved() {
        let preferences = ModulePreferences {
            modules: vec![
                ModulePreference {
                    module: IslandModule::Tasks,
                    enabled: true,
                },
                ModulePreference {
                    module: IslandModule::Music,
                    enabled: true,
                },
                ModulePreference {
                    module: IslandModule::Focus,
                    enabled: false,
                },
                ModulePreference {
                    module: IslandModule::Today,
                    enabled: false,
                },
                ModulePreference {
                    module: IslandModule::Shelf,
                    enabled: false,
                },
                ModulePreference {
                    module: IslandModule::Mail,
                    enabled: false,
                },
            ],
        };
        assert_eq!(
            preferences.visible_modules(),
            vec![IslandModule::Tasks, IslandModule::Music]
        );
    }
}
