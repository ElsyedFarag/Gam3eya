import { useEffect } from "react";
import {
  HttpTransportType,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import { useQueryClient } from "@tanstack/react-query";
import toast from "react-hot-toast";
import { API_ORIGIN, api, tokenStorage } from "../lib/api";
import { useAuthStore } from "../store/authStore";
import { useRealtimeStore } from "../store/realtimeStore";

const HUB_URL = `${API_ORIGIN}/hubs/notifications`;
const NOTIFICATION_EVENT = "notification";

interface PushedNotification {
  id: string;
  title: string;
  message: string;
  type: string;
  createdAt: string;
}

/** Wait that grows 1s, 2s, 4s ... capped at 30s. */
function backoff(attempt: number) {
  return Math.min(30_000, 1000 * 2 ** Math.min(attempt, 5));
}

/**
 * Keeps one live connection to the notification hub while signed in; each
 * pushed notification refreshes the bell/list and shows a toast.
 *
 * Strictly an enhancement: if the socket can't connect, nothing breaks -
 * useNotifications keeps polling (every 45 s while disconnected) exactly as
 * before, and everything the user needs is still reachable via REST.
 */
export function useRealtimeNotifications() {
  const isAuthenticated = useAuthStore((s) => s.isAuthenticated);
  const queryClient = useQueryClient();
  const setConnected = useRealtimeStore((s) => s.setConnected);

  useEffect(() => {
    if (!isAuthenticated) return;

    let disposed = false;
    let retryTimer: ReturnType<typeof setTimeout> | undefined;

    const refresh = () => {
      void queryClient.invalidateQueries({ queryKey: ["notifications"] });
    };

    const connection = new HubConnectionBuilder()
      .withUrl(HUB_URL, {
        // Called again on every (re)connect, so a token refreshed by the REST
        // interceptor in the meantime is picked up automatically.
        accessTokenFactory: () => tokenStorage.getAccessToken() ?? "",
        withCredentials: false, // 👈 ضيف ده
        transport:
          HttpTransportType.WebSockets |
          HttpTransportType.ServerSentEvents |
          HttpTransportType.LongPolling,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10_000, 30_000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on(NOTIFICATION_EVENT, (n: PushedNotification) => {
      refresh();
      toast(n.title, { icon: "🔔", duration: 5000 });
    });

    connection.onreconnecting(() => setConnected(false));
    connection.onreconnected(() => {
      setConnected(true);
      // Anything raised while the socket was down was never pushed.
      refresh();
    });
    connection.onclose(() => {
      setConnected(false);
      if (!disposed) scheduleStart(1);
    });

    async function start(attempt: number) {
      if (disposed || connection.state !== HubConnectionState.Disconnected)
        return;
      try {
        if (attempt > 0) {
          // After a long outage the stored access token may have expired.
          // Any authenticated REST call makes the axios interceptor refresh
          // it; /feature-flags is the cheapest one (served from memory).
          await api.get("/feature-flags");
        }
        await connection.start();
        if (disposed) {
          await connection.stop();
          return;
        }
        setConnected(true);
        refresh();
      } catch {
        scheduleStart(attempt + 1);
      }
    }

    function scheduleStart(attempt: number) {
      if (disposed) return;
      retryTimer = setTimeout(() => void start(attempt), backoff(attempt));
    }

    void start(0);

    return () => {
      disposed = true;
      if (retryTimer) clearTimeout(retryTimer);
      setConnected(false);
      void connection.stop();
    };
  }, [isAuthenticated, queryClient, setConnected]);
}
