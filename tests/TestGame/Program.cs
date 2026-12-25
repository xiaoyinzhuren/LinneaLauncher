// Stand-in game executable used by the UI automation tests.
// Lives in a folder as "YuanShen.exe"; ignores its arguments and stays alive
// until the launcher (or the test) terminates it.
Console.WriteLine("TestGame started");
Thread.Sleep(Timeout.Infinite);
