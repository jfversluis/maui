using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Maui.Handlers;

namespace Microsoft.Maui.DeviceTests.Stubs
{
	public class ButtonWithContainerStub : ButtonStub
	{
	}


	public class ButtonWithContainerStubHandler : ButtonHandler
	{
		public override void SetVirtualView(IView view)
		{
			base.SetVirtualView(view);
#if ANDROID
			ContainerView = new WrapperView(Context);
#elif LINUX
			throw new NotSupportedException("Linux has no WrapperView; ViewHandler<TVirtualView, TPlatformView>.SetupContainer is a no-op there.");
#else
			ContainerView = new WrapperView();
#endif
		}
	}
}
