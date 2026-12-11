#ifndef QIYU_FFI_H
#define QIYU_FFI_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#define QIYU_MODE_COLLAPSED 0u
#define QIYU_MODE_EXPANDED  1u

uint32_t qiyu_abi_version(void);
char *qiyu_scene_json(uint32_t mode);
char *qiyu_panel_json(float work_x, float work_y, float work_width, float work_height, uint32_t dock, uint32_t mode);
void qiyu_string_free(char *ptr);

#ifdef __cplusplus
}
#endif

#endif
