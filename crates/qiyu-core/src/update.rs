use serde::{Deserialize, Serialize};
use serde_json::Value;

use crate::{compare_versions, network_url_allowed, NetworkPurpose};

const MAX_MANIFEST_BYTES: usize = 64 * 1024;
const MAX_NOTES_BYTES: usize = 8192;
const MAX_ARTIFACT_BYTES: u64 = 4 * 1024 * 1024 * 1024;

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct UpdateManifestValidation {
    pub valid: bool,
    pub artifact_url: bool,
    pub sha256_required: bool,
    pub errors: Vec<&'static str>,
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct UpdateManifest {
    version: String,
    url: String,
    notes: Option<String>,
    sha256: Option<String>,
    size: Option<u64>,
}

/// Validates update metadata before the shell exposes a release action.
///
/// Direct package downloads require a SHA-256 digest. Human-facing release
/// pages may omit it because no package bytes are downloaded from that URL.
pub fn validate_update_manifest_json(json: &str, extra_hosts: &str) -> UpdateManifestValidation {
    let mut validation = UpdateManifestValidation {
        valid: false,
        artifact_url: false,
        sha256_required: false,
        errors: Vec::new(),
    };
    if json.is_empty() || json.len() > MAX_MANIFEST_BYTES {
        validation.errors.push("manifest size");
        return validation;
    }
    let manifest: UpdateManifest = match serde_json::from_str(json) {
        Ok(value) => value,
        Err(_) => {
            validation.errors.push("manifest structure");
            return validation;
        }
    };
    if manifest.version.is_empty()
        || manifest.version.len() > 64
        || compare_versions(&manifest.version, &manifest.version).is_none()
    {
        validation.errors.push("version");
    }
    if !network_url_allowed(&manifest.url, NetworkPurpose::Update, extra_hosts) {
        validation.errors.push("url");
    }
    if manifest
        .notes
        .as_ref()
        .is_some_and(|notes| notes.len() > MAX_NOTES_BYTES)
    {
        validation.errors.push("notes");
    }
    validation.artifact_url = is_artifact_url(&manifest.url);
    validation.sha256_required = validation.artifact_url;
    if manifest
        .sha256
        .as_ref()
        .is_some_and(|hash| !valid_sha256(hash))
    {
        validation.errors.push("sha256");
    }
    if validation.artifact_url && manifest.sha256.is_none() {
        validation.errors.push("sha256 required");
    }
    if manifest
        .size
        .is_some_and(|size| size == 0 || size > MAX_ARTIFACT_BYTES)
    {
        validation.errors.push("size");
    }
    validation.valid = validation.errors.is_empty();
    validation
}

fn valid_sha256(value: &str) -> bool {
    value.len() == 64 && value.bytes().all(|byte| byte.is_ascii_hexdigit())
}

fn is_artifact_url(url: &str) -> bool {
    let path = url
        .split(['?', '#'])
        .next()
        .unwrap_or(url)
        .to_ascii_lowercase();
    [
        ".dmg", ".pkg", ".zip", ".exe", ".msi", ".msix", ".appx", ".tar.gz", ".tgz", ".7z",
    ]
    .iter()
    .any(|extension| path.ends_with(extension))
}

pub fn is_update_manifest_object(value: &Value) -> bool {
    value.is_object()
}

#[cfg(test)]
mod tests {
    use super::*;

    const HASH: &str = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    #[test]
    fn release_page_manifest_does_not_require_a_digest() {
        let json = r#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/tag/v0.2.0","notes":"Notes"}"#;
        let result = validate_update_manifest_json(json, "");
        assert!(result.valid);
        assert!(!result.artifact_url);
    }

    #[test]
    fn direct_package_requires_valid_sha256_and_size_bounds() {
        let missing = r#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg"}"#;
        let result = validate_update_manifest_json(missing, "");
        assert!(!result.valid);
        assert!(result.errors.contains(&"sha256 required"));

        let valid = format!(
            r#"{{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg","sha256":"{HASH}","size":123456}}"#
        );
        assert!(validate_update_manifest_json(&valid, "").valid);

        let bad = r#"{"version":"0.2.0","url":"https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg","sha256":"bad","size":0}"#;
        let result = validate_update_manifest_json(bad, "");
        assert!(!result.valid);
        assert!(result.errors.contains(&"sha256"));
        assert!(result.errors.contains(&"size"));
    }

    #[test]
    fn rejects_foreign_hosts_versions_and_malformed_manifests() {
        let foreign = format!(
            r#"{{"version":"0.2.0","url":"https://downloads.example.com/Qiyu.dmg","sha256":"{HASH}"}}"#
        );
        assert!(!validate_update_manifest_json(&foreign, "").valid);
        assert!(validate_update_manifest_json(&foreign, "downloads.example.com").valid);

        let bad_version = r#"{"version":"one.two","url":"https://github.com/example/releases"}"#;
        assert!(!validate_update_manifest_json(bad_version, "").valid);
        assert!(!validate_update_manifest_json("[]", "").valid);
        assert!(!validate_update_manifest_json("not json", "").valid);
    }
}
