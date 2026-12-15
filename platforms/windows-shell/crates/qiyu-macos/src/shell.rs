//! macOS 系统 shell 集成。

use std::path::{Path, PathBuf};
use std::process::Command;

pub fn open_path(path: &Path) -> Result<(), String> {
    let status = Command::new("/usr/bin/open")
        .arg(path)
        .status()
        .map_err(|error| format!("无法打开：{error}"))?;
    if status.success() {
        Ok(())
    } else {
        Err("系统拒绝打开该地址".into())
    }
}

/// Finder 中显示文件。
pub fn reveal(path: &Path) -> Result<(), String> {
    let status = Command::new("/usr/bin/open")
        .arg("-R")
        .arg(path)
        .status()
        .map_err(|error| format!("无法在访达中显示：{error}"))?;
    if status.success() {
        Ok(())
    } else {
        Err("系统拒绝在访达中显示该文件".into())
    }
}

/// 通过系统文件选择器选择文件；取消时返回空列表。
pub fn pick_files(
    prompt: &str,
    extensions: &[&str],
    multiple: bool,
) -> Result<Vec<PathBuf>, String> {
    let allowed: Vec<String> = extensions
        .iter()
        .filter(|ext| !ext.is_empty() && ext.chars().all(|ch| ch.is_ascii_alphanumeric()))
        .map(|ext| format!("\"{ext}\""))
        .collect();
    let of_type = if allowed.is_empty() {
        String::new()
    } else {
        format!(" of type {{{}}}", allowed.join(", "))
    };
    let multiple_clause = if multiple {
        " with multiple selections allowed"
    } else {
        ""
    };
    let script = format!(
        r#"on run argv
    set promptText to item 1 of argv
    set chosen to choose file with prompt promptText{of_type}{multiple_clause}
    if class of chosen is list then
        set output to ""
        repeat with itemFile in chosen
            set output to output & (POSIX path of itemFile) & linefeed
        end repeat
        return output
    else
        return POSIX path of chosen
    end if
end run"#
    );
    let output = Command::new("/usr/bin/osascript")
        .arg("-e")
        .arg(script)
        .arg(prompt)
        .output()
        .map_err(|error| format!("无法打开文件选择器：{error}"))?;
    if !output.status.success() {
        let stderr = String::from_utf8_lossy(&output.stderr);
        if stderr.contains("User canceled") || stderr.contains("-128") {
            return Ok(Vec::new());
        }
        return Err("文件选择器不可用".into());
    }
    let stdout = String::from_utf8_lossy(&output.stdout);
    Ok(stdout
        .lines()
        .map(str::trim)
        .filter(|line| !line.is_empty())
        .map(PathBuf::from)
        .collect())
}

/// 使用系统通知中心发送本地提醒（不读取通知内容）。
pub fn notify(title: &str, body: &str, sound: bool) -> Result<(), String> {
    let script = if sound {
        r#"on run argv
    display notification (item 2 of argv) with title (item 1 of argv) sound name "default"
end run"#
    } else {
        r#"on run argv
    display notification (item 2 of argv) with title (item 1 of argv)
end run"#
    };
    let status = Command::new("/usr/bin/osascript")
        .arg("-e")
        .arg(script)
        .arg(title)
        .arg(body)
        .status()
        .map_err(|error| format!("无法发送系统通知：{error}"))?;
    if status.success() {
        Ok(())
    } else {
        Err("系统拒绝发送通知".into())
    }
}
