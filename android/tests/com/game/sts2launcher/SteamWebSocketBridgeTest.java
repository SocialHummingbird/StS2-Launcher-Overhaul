package com.game.sts2launcher;

import okio.ByteString;
import org.junit.Test;
import static org.junit.Assert.*;

public class SteamWebSocketBridgeTest {
    @Test public void preserveFrameOrderAndBoundaries() {
        SteamWebSocketBridge.Inbox inbox = new SteamWebSocketBridge.Inbox();
        assertEquals("", inbox.poll());
        inbox.opened();
        assertTrue(inbox.offer(ByteString.of((byte)1, (byte)2, (byte)3)));
        assertTrue(inbox.offer(ByteString.of((byte)4)));
        assertEquals("open", inbox.poll());
        assertEquals("data:AQID\nBA==", inbox.poll());
        assertEquals("", inbox.poll());
    }

    @Test public void closeDiscardsQueuedData() {
        SteamWebSocketBridge.Inbox inbox = new SteamWebSocketBridge.Inbox();
        inbox.opened();
        inbox.offer(ByteString.encodeUtf8("fixture"));
        inbox.close();
        inbox.opened();
        assertFalse(inbox.offer(ByteString.encodeUtf8("fixture")));
        assertEquals("closed", inbox.poll());
    }

    @Test public void remoteCloseDrainsCompleteRepliesAcrossPolls() {
        SteamWebSocketBridge.Inbox inbox = new SteamWebSocketBridge.Inbox();
        inbox.opened();
        assertEquals("open", inbox.poll());
        for (int i = 0; i < 33; i++) assertTrue(inbox.offer(ByteString.encodeUtf8("a")));
        inbox.remoteClosed();
        assertTrue(inbox.isClosed());
        assertEquals("data:" + "YQ==\n".repeat(31) + "YQ==", inbox.poll());
        assertEquals("data:YQ==", inbox.poll());
        assertEquals("closed", inbox.poll());
    }

    @Test public void overflowFailsClosed() {
        SteamWebSocketBridge.Inbox inbox = new SteamWebSocketBridge.Inbox();
        inbox.opened();
        ByteString block = ByteString.of(new byte[1024 * 1024]);
        for (int i = 0; i < 16; i++) assertTrue(inbox.offer(block));
        assertFalse(inbox.offer(block));
        assertEquals("closed", inbox.poll());
    }
}
