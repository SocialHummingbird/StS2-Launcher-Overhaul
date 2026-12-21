#include <assert.h>
#include <stdio.h>
#include "workshop.h"

static void
check_store (const char *mvid, unsigned token, unsigned size, unsigned offset, unsigned slot)
{
	unsigned char il[] = { 0xfe, 0x0e, slot, 0, 0xfe, 0x0c, slot, 0, 0x45 };
	assert (sts2_loop_store (mvid, token, size, offset, slot, il));
	assert (!sts2_loop_store (NULL, token, size, offset, slot, il));
	assert (!sts2_loop_store ("another-build", token, size, offset, slot, il));
	assert (!sts2_loop_store (mvid, token + 1, size, offset, slot, il));
	assert (!sts2_loop_store (mvid, token, size - 1, offset, slot, il));
	assert (!sts2_loop_store (mvid, token, size, offset + 1, slot, il));
	assert (!sts2_loop_store (mvid, token, size, offset, slot + 1, il));
	for (unsigned i = 0; i < sizeof il; i++) {
		il [i] ^= 1;
		assert (!sts2_loop_store (mvid, token, size, offset, slot, il));
		il [i] ^= 1;
	}
}

int
main (void)
{
	const char *config = "9565578B-2F04-4375-BE6C-9D8404298D45";
	const char *speed = "86D3198A-1EBD-42DA-AD84-1F66C7094376";
	assert (sts2_workshop_module (config) && sts2_workshop_module (speed));
	assert (!sts2_workshop_module (NULL) && !sts2_workshop_module ("unrelated"));
	check_store (config, 0x060000fd, 10135, 0x6b, 12);
	check_store (speed, 0x06000335, 9722, 0x8e, 8);
	unsigned char il[] = { 0xfe, 0x0e, 12, 0, 0xfe, 0x0c, 12, 0, 0x45 };
	assert (!sts2_loop_store (speed, 0x060000fd, 10135, 0x6b, 12, il));
	puts ("PASS Workshop Mono module and loop checks");
}
