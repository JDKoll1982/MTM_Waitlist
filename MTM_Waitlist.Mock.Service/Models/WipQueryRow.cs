namespace MTM_Waitlist.Mock.Service.Models;

/// <summary>
/// One row on the WIP query surface: what the surface answers, and how much of it.
/// </summary>
/// <param name="Name">The name a caller asks for, or the route that carries it.</param>
/// <param name="Detail">What the surface returns for it.</param>
public sealed record WipQueryRow(string Name, string Detail);
