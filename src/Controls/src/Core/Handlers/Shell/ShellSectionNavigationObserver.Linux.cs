#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;

namespace Microsoft.Maui.Controls.Handlers;

internal sealed class ShellSectionNavigationObserver : IDisposable
{
	readonly ShellSection _section;
	readonly Action<Page?> _displayPage;
	readonly Action? _badgeChanged;

	public ShellSectionNavigationObserver(ShellSection section, Action<Page?> displayPage, Action? badgeChanged = null)
	{
		_section = section;
		_displayPage = displayPage;
		_badgeChanged = badgeChanged;
		((IShellSectionController)section).NavigationRequested += OnNavigationRequested;
		section.PropertyChanged += OnPropertyChanged;
	}

	public void Refresh() => _displayPage(GetCurrentPage());

	Page? GetCurrentPage() => _section.Stack.Count > 1
		? _section.Stack[^1]
		: GetRootPage();

	Page? GetRootPage() => (_section.CurrentItem as IShellContentController)?.GetOrCreateContent();

	void OnNavigationRequested(object? sender, NavigationRequestedEventArgs args)
	{
		// MAUI 10 raises PopToRoot before replacing the section's stack.
		_displayPage(args.RequestType == NavigationRequestType.PopToRoot ? GetRootPage() : GetCurrentPage());
	}

	void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
	{
		if (args.PropertyName == nameof(ShellSection.CurrentItem))
			Refresh();
		else if (args.PropertyName == BaseShellItem.BadgeTextProperty.PropertyName
			|| args.PropertyName == BaseShellItem.BadgeColorProperty.PropertyName
			|| args.PropertyName == BaseShellItem.BadgeTextColorProperty.PropertyName)
			_badgeChanged?.Invoke();
	}

	public void Dispose()
	{
		((IShellSectionController)_section).NavigationRequested -= OnNavigationRequested;
		_section.PropertyChanged -= OnPropertyChanged;
	}
}
