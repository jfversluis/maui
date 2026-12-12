#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Microsoft.Maui.ApplicationModel
{
	partial class AppActionsImplementation : IAppActions
	{
		readonly object actionsLock = new();
		List<AppAction> actions = new();

		public bool IsSupported => true;

		public Task<IEnumerable<AppAction>> GetAsync()
		{
			lock (actionsLock)
				return Task.FromResult<IEnumerable<AppAction>>(actions.ToList());
		}

		public Task SetAsync(IEnumerable<AppAction> actions)
		{
			ArgumentNullException.ThrowIfNull(actions);

			var newActions = actions.ToList();
			lock (actionsLock)
				this.actions = newActions;

			return Task.CompletedTask;
		}

		public event EventHandler<AppActionEventArgs>? AppActionActivated;

		/// <summary>
		/// Raises <see cref="AppActionActivated"/> for a registered action, for example from command-line or D-Bus activation.
		/// </summary>
		internal bool InvokeAction(string actionId)
		{
			AppAction? action;
			lock (actionsLock)
				action = actions.FirstOrDefault(a => a.Id == actionId);

			if (action is null)
				return false;

			AppActionActivated?.Invoke(null, new AppActionEventArgs(action));
			return true;
		}
	}
}
