#ifndef QIYU_FFI_H
#define QIYU_FFI_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define QIYU_MODE_COLLAPSED 0u
#define QIYU_MODE_EXPANDED  1u
#define QIYU_MASCOT_IDLE    0u
#define QIYU_MASCOT_HAPPY   1u
#define QIYU_MASCOT_CURIOUS 2u
#define QIYU_MASCOT_SLEEPY  3u
#define QIYU_MASCOT_ALERT   4u
#define QIYU_MASCOT_FOCUS   5u
#define QIYU_PERMISSION_NOT_DETERMINED 0u
#define QIYU_PERMISSION_AUTHORIZED     1u
#define QIYU_PERMISSION_DENIED         2u
#define QIYU_PERMISSION_RESTRICTED     3u
#define QIYU_PERMISSION_ACTION_NONE          0u
#define QIYU_PERMISSION_ACTION_REQUEST       1u
#define QIYU_PERMISSION_ACTION_OPEN_SETTINGS 2u
#define QIYU_NETWORK_WEATHER       0u
#define QIYU_NETWORK_LYRICS        1u
#define QIYU_NETWORK_UPDATE        2u
#define QIYU_NETWORK_MEDIA_ARTWORK 3u

uint32_t qiyu_abi_version(void);
uint32_t qiyu_permission_action(uint32_t status, uint32_t request_attempted, uint32_t can_request, uint32_t user_initiated);
uint32_t qiyu_network_url_allowed(const char *url, uint32_t purpose, const char *extra_hosts);
char *qiyu_storage_json(const char *root, const char *request_json);
char *qiyu_diagnostics_sanitize(const char *text, const char *home_paths_json, uint32_t max_bytes);
char *qiyu_update_manifest_validate_json(const char *manifest_json, const char *extra_hosts);
float qiyu_music_bar_height(uint32_t index, double seconds);
char *qiyu_glance_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_app_snapshot_json(void);
char *qiyu_app_command_json(const char *snapshot_json, const char *request_json);
char *qiyu_app_patch_json(const char *snapshot_json, const char *patch_json);
char *qiyu_scene_json(uint32_t mode);
char *qiyu_scene_for_dock_json(uint32_t mode, uint32_t dock);
char *qiyu_scene_for_dock_module_json(uint32_t mode, uint32_t dock, uint32_t module, uint32_t primary_active);
char *qiyu_scene_for_dock_module_localized_json(uint32_t mode, uint32_t dock, uint32_t module, uint32_t primary_active, uint32_t locale);
char *qiyu_scene_for_dock_module_configured_json(uint32_t mode, uint32_t dock, uint32_t module, uint32_t primary_active, uint32_t locale, const char *preferences_json);
char *qiyu_media_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *session_json);
char *qiyu_media_scene_for_dock_configured_json(uint32_t dock, uint32_t locale, const char *session_json, const char *preferences_json);
char *qiyu_lyrics_timeline_json(const char *lrc);
char *qiyu_notification_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_wireless_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_telemetry_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_temporal_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_today_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_tasks_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_focus_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_shelf_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_mail_scene_for_dock_json(uint32_t dock, uint32_t locale, const char *snapshot_json);
char *qiyu_mail_fetch_json(const char *config_json);
char *qiyu_mascot_scene_json(uint32_t dock, uint32_t expression, double seconds);
float qiyu_motion_value(float start, float target, double elapsed_ms, double duration_ms, uint32_t easing, float spring_stiffness, uint32_t reduce_motion);
double qiyu_motion_retarget_duration(double base_duration_ms, double minimum_duration_ms, float current, float target);
char *qiyu_theme_validate_json(const char *theme_json);
int32_t qiyu_version_compare(const char *left, const char *right);
char *qiyu_oled_offset_json(double seconds);
char *qiyu_panel_json(float work_x, float work_y, float work_width, float work_height, uint32_t dock, uint32_t mode);
char *qiyu_panel_scaled_json(float work_x, float work_y, float work_width, float work_height, uint32_t dock, uint32_t mode, float scale);
uint32_t qiyu_nearest_dock(float work_x, float work_y, float work_width, float work_height, float pointer_x, float pointer_y, uint32_t current_dock);
uint32_t qiyu_nearest_dock_optional(float work_x, float work_y, float work_width, float work_height, float pointer_x, float pointer_y);
char *qiyu_floating_placement_json(float work_x, float work_y, float work_width, float work_height, float x, float y, uint32_t dock, float scale);
char *qiyu_clamp_window_json(float window_x, float window_y, float window_width, float window_height, float work_x, float work_y, float work_width, float work_height);
void qiyu_string_free(char *ptr);

#ifdef __cplusplus
}
#endif

#endif
