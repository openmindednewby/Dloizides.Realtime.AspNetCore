# Dloizides.Realtime.AspNetCore

Audience-scoped live updates over SignalR WebSockets.

- The app implements `ILiveAudienceResolver`: from the connecting request it returns the audiences (for example `tenant:<id>`) the user may join. None closes the socket. The client never names an audience.
- The socket must come from the same origin as the host or from `LiveOptions.AllowedOrigins`.
- Each `ILiveSource` is read once per `PollInterval` for each active audience, through one member's request; only a changed snapshot is pushed.
- Clients receive `{ topic, payload }` on the `live` method. Pair with `@dloizides/live-query`, which polls when the socket is down.

```csharp
builder.Services.AddLiveUpdates<MyAudienceResolver>(o => o.PollInterval = TimeSpan.FromSeconds(15));
builder.Services.AddLiveSource<MyDashboardSource>();
app.MapLiveHub("/api/live");
```
