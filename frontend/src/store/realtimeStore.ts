import { create } from 'zustand';

/**
 * Whether the live notification connection is currently up. Lets polling
 * hooks back off while pushes are arriving and fall back to normal polling
 * the moment the socket drops.
 */
interface RealtimeState {
  connected: boolean;
  setConnected: (connected: boolean) => void;
}

export const useRealtimeStore = create<RealtimeState>((set) => ({
  connected: false,
  setConnected: (connected) => set({ connected }),
}));
