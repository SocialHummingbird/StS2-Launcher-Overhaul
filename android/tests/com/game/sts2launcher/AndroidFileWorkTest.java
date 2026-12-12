package com.game.sts2launcher;

import org.junit.Test;
import java.util.concurrent.*;
import static org.junit.Assert.*;

public final class AndroidFileWorkTest {
    @Test public void frameThreadSubmitsAndPollsWithoutWaitingForFiles() throws Exception {
        ExecutorService executor = Executors.newSingleThreadExecutor();
        AndroidFileWork work = new AndroidFileWork(executor);
        CountDownLatch release = new CountDownLatch(1);
        CountDownLatch started = new CountDownLatch(1);
        CountDownLatch retry = new CountDownLatch(1);
        Thread frame = Thread.currentThread();
        try {
            String first = work.submit(() -> {
                assertNotSame(frame, Thread.currentThread());
                started.countDown();
                assertTrue(release.await(5, TimeUnit.SECONDS));
                return "";
            });
            assertTrue(started.await(5, TimeUnit.SECONDS));
            String second = work.submit(() -> { retry.countDown(); return "hash"; });
            assertEquals("", work.poll(first));
            assertEquals("", work.poll(second));
            assertEquals(1L, retry.getCount());
            release.countDown();
            executor.shutdown();
            assertTrue(executor.awaitTermination(5, TimeUnit.SECONDS));
            assertEquals("+", work.poll(first));
            assertEquals("+hash", work.poll(second));
            assertTrue(work.poll(first).startsWith("-"));
        } finally {
            release.countDown();
            executor.shutdownNow();
        }
    }

    @Test public void workerFailureIsReportedOnce() {
        AndroidFileWork work = new AndroidFileWork(Runnable::run);
        String id = work.submit(() -> { throw new java.io.IOException("copy failed"); });
        String error = work.poll(id);
        assertTrue(error.startsWith("-") && error.contains("copy failed"));
        assertFalse(work.poll(id).contains("copy failed"));
    }
}
