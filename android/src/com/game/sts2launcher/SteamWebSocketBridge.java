package com.game.sts2launcher;

import java.util.ArrayDeque;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;
import okhttp3.OkHttpClient;
import okhttp3.Request;
import okhttp3.Response;
import okhttp3.WebSocket;
import okhttp3.WebSocketListener;
import okio.ByteString;

/** Godot calls these methods on its frame thread. All network I/O is on OkHttp workers. */
public final class SteamWebSocketBridge {
    private static final AtomicInteger nextId = new AtomicInteger();
    private static final ConcurrentHashMap<Integer, Socket> sockets = new ConcurrentHashMap<>();
    private static final OkHttpClient http = new OkHttpClient.Builder()
            .pingInterval(25, TimeUnit.SECONDS)
            .connectTimeout(8, TimeUnit.SECONDS)
            .readTimeout(8, TimeUnit.SECONDS)
            .retryOnConnectionFailure(false)
            .followRedirects(false).followSslRedirects(false).build();

    public static int openSocket(String host, int port) {
        if (host == null || !host.matches("[a-zA-Z0-9.-]+") || port < 1 || port > 65535) return 0;
        Request request = new Request.Builder().url("wss://" + host + ":" + port + "/cmsocket/").build();
        int id = nextId.incrementAndGet();
        Socket state = new Socket();
        state.ws = http.newWebSocket(request, state);
        sockets.put(id, state);
        return id;
    }

    public static String pollSocket(int id) {
        Socket state = sockets.get(id);
        return state == null ? "closed" : state.inbox.poll();
    }

    public static boolean writeSocket(int id, String encoded) {
        Socket state = sockets.get(id);
        if (state == null || encoded == null || state.inbox.isClosed()) return false;
        ByteString bytes = ByteString.decodeBase64(encoded);
        return bytes != null && state.ws.send(bytes);
    }

    public static void closeSocket(int id) {
        Socket state = sockets.remove(id);
        if (state == null) return;
        state.inbox.close();
        state.ws.cancel();
    }

    // A stalled or backgrounded renderer must not grow a queue indefinitely.
    // Preserve message boundaries and return bursts in a single bridge call.
    static final class Inbox {
        private static final int MAX_BYTES = 16 * 1024 * 1024;
        private final ArrayDeque<ByteString> frames = new ArrayDeque<>();
        private int bytes;
        private boolean closed;
        private boolean opened;

        synchronized void opened() { if (!closed) opened = true; }
        synchronized boolean isClosed() { return closed; }
        // The renderer may still need a final response delivered before EOF.
        // Local cancellation and overflow discard queued data immediately.
        synchronized void remoteClosed() { closed = true; }
        synchronized void close() {
            closed = true;
            frames.clear();
            bytes = 0;
        }

        synchronized boolean offer(ByteString frame) {
            if (closed) return false;
            if (frames.size() >= 1024 || frame.size() > MAX_BYTES - bytes) {
                close();
                return false;
            }
            frames.addLast(frame);
            bytes += frame.size();
            return true;
        }

        synchronized String poll() {
            if (closed && frames.isEmpty()) return "closed";
            if (opened) { opened = false; return "open"; }
            if (frames.isEmpty()) return "";
            StringBuilder data = new StringBuilder("data:");
            for (int i = 0; i < 32 && !frames.isEmpty() && data.length() < 256 * 1024; i++) {
                ByteString frame = frames.removeFirst();
                bytes -= frame.size();
                if (i > 0) data.append('\n');
                data.append(frame.base64());
            }
            return data.toString();
        }
    }

    private static final class Socket extends WebSocketListener {
        final Inbox inbox = new Inbox();
        WebSocket ws;
        @Override public void onOpen(WebSocket socket, Response response) { inbox.opened(); }
        @Override public void onMessage(WebSocket socket, ByteString bytes) {
            if (!inbox.offer(bytes)) socket.cancel();
        }
        @Override public void onMessage(WebSocket socket, String text) {
            inbox.close();
            socket.cancel();
        }
        @Override public void onClosing(WebSocket socket, int code, String reason) {
            inbox.remoteClosed();
            socket.close(1000, null);
        }
        @Override public void onClosed(WebSocket socket, int code, String reason) { inbox.remoteClosed(); }
        @Override public void onFailure(WebSocket socket, Throwable error, Response response) { inbox.remoteClosed(); }
    }
}
