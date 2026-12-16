/** AUTH-003.FR-12: session changes propagate to other tabs of the same origin. */
export type AuthBroadcast = { type: 'logout' } | { type: 'login' }

const CHANNEL = 'nexora-auth'

export function broadcastAuth(message: AuthBroadcast) {
  if (typeof BroadcastChannel === 'undefined') return
  const channel = new BroadcastChannel(CHANNEL)
  channel.postMessage(message)
  channel.close()
}

export function subscribeAuth(listener: (message: AuthBroadcast) => void): () => void {
  if (typeof BroadcastChannel === 'undefined') return () => undefined
  const channel = new BroadcastChannel(CHANNEL)
  channel.onmessage = (event: MessageEvent<AuthBroadcast>) => {
    listener(event.data)
  }
  return () => {
    channel.close()
  }
}
