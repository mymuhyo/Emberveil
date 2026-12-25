# Registers the machine the user started on the Colab website under the name "orrin" in the tool's own session list.
import colab_cli.cli  # sets up the shared state
from colab_cli.common import state
from colab_cli.state import SessionState
a = [x for x in state.client.list_assignments()]
assert len(a) == 1, f'{len(a)} machines'
a = a[0]; p = a.runtime_proxy_info
state.store.add(SessionState(name='orrin', token=p.token, url=p.url, endpoint=a.endpoint, token_expires_at=p.expires_at(), variant='GPU', accelerator=a.accelerator.value, machine_shape=a.machine_shape.name)); print('linked', a.accelerator.value)
