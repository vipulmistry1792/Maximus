-- CCS.DataService — CCS1025 — server connection (ServerConfiguration)
-- Part of the machine-wise SQL tree. See this folder's README.md for run order.

-- CCS1025
INSERT INTO ServerConfiguration (ServerId, Name, Description, Protocol, EndpointUrl, UseSecurity, ReconnectDelayMs, PollIntervalMs, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025-S7', 'CCS 1025 Roller Compactor (S7)', 'Native S7; endpoint from WinCC S7ONLINE connection params', 'S7', 's7://192.100.100.1?rack=0&slot=1', 0, 5000, 1000, 1, '2026-07-27T00:00:00+00:00', 'seed-gen');
INSERT INTO ServerConfiguration (ServerId, Name, Description, Protocol, EndpointUrl, UseSecurity, ReconnectDelayMs, PollIntervalMs, Enabled, CreatedAtUtc, CreatedBy)
VALUES ('CCS1025-DA', 'CCS 1025 Roller Compactor (DA)', 'OPC DA via WinCC OPCServer.WinCC.1 (disabled by default)', 'Da', 'OPCServer.WinCC.1', 0, 5000, 1000, 0, '2026-07-27T00:00:00+00:00', 'seed-gen');
