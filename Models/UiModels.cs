namespace KitchenManagementSystem.Models;

/// <summary>
/// Small UI models for reusable Razor partials (stat cards, empty states, modals).
/// Keeps partials strongly typed instead of using ViewData magic strings.
/// </summary>
public record StatCardModel(
    string Label,
    string Value,
    string Icon,
    bool Dark = false,
    string? Sub = null);

public record EmptyStateModel(
    string Title,
    string? Message = null,
    string Icon = "inbox");

public record ModalModel(
    string Id,
    string Title,
    string? BodyHtml = null);
