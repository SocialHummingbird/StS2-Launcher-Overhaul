package com.game.sts2launcher;

import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.Executor;
import java.util.concurrent.FutureTask;

// Godot submits and polls on its frame thread. Only the serial worker touches the files.
final class AndroidFileWork {
    private final Executor worker;
    private final Map<String, FutureTask<String>> pending = new HashMap<>();
    private long nextId;

    AndroidFileWork(Executor worker) {
        this.worker = worker;
    }

    synchronized String submit(Callable<String> action) {
        FutureTask<String> task = new FutureTask<>(action);
        String id = Long.toString(++nextId);
        worker.execute(task);
        pending.put(id, task);
        return id;
    }

    // A successful cache preparation has an empty payload, distinct from a pending result.
    synchronized String poll(String id) {
        FutureTask<String> task = pending.get(id);
        if (task == null) return "-Unknown Android file operation";
        if (!task.isDone()) return "";
        pending.remove(id);
        try {
            String result = task.get();
            return result == null ? "-Android file operation returned no result" : "+" + result;
        } catch (InterruptedException interrupted) {
            Thread.currentThread().interrupt();
            return "-Interrupted reading Android file result";
        } catch (java.util.concurrent.ExecutionException error) {
            return "-" + error.getCause();
        }
    }
}
