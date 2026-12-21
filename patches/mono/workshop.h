#pragma once

#include <stdbool.h>
#include <string.h>

/* Mono stores the module version ID as an uppercase GUID. */
#define STS2_MODCONFIG_MVID "9565578B-2F04-4375-BE6C-9D8404298D45"
#define STS2_SPEEDX_MVID "86D3198A-1EBD-42DA-AD84-1F66C7094376"

static inline bool
sts2_workshop_module (const char *mvid)
{
	return mvid && (!strcmp (mvid, STS2_MODCONFIG_MVID) || !strcmp (mvid, STS2_SPEEDX_MVID));
}

/* Only these two loop headers are entered exclusively by later branches
 * carrying one int32. Require the exact stloc / ldloc / switch sequence. */
static inline bool
sts2_loop_store (const char *mvid, unsigned token, unsigned size, unsigned offset,
                 unsigned slot, const unsigned char *ip)
{
	const char *expected;
	if (token == 0x060000fd && size == 10135 && offset == 0x6b && slot == 12)
		expected = STS2_MODCONFIG_MVID;
	else if (token == 0x06000335 && size == 9722 && offset == 0x8e && slot == 8)
		expected = STS2_SPEEDX_MVID;
	else
		return false;

	const unsigned char loop[] = { 0xfe, 0x0e, (unsigned char)slot, 0,
	                               0xfe, 0x0c, (unsigned char)slot, 0, 0x45 };
	return mvid && !strcmp (mvid, expected) && !memcmp (ip, loop, sizeof loop);
}
