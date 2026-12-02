# Virtual MCU peripheral simulators

Folder layout follows the confirmed TAE32G58xx LL baseline (23 modules).

| Folder | Status |
|---|---|
| `_Shared/PassthroughPeripheral` | Default for modules without specialized behavior |
| `GPIO` | Specialized simulator (existing) |
| `RCU` | Specialized simulator (existing) |
| Other module folders | Skeleton only — runtime still uses Passthrough |

Do not invent peripheral behavior. Deep simulation for remaining modules is gated after Phase 7 confirmation.
