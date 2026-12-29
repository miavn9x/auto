import com.sun.jdi.Bootstrap;
import com.sun.jdi.ClassLoaderReference;
import com.sun.jdi.ClassType;
import com.sun.jdi.ClassObjectReference;
import com.sun.jdi.Location;
import com.sun.jdi.Method;
import com.sun.jdi.ReferenceType;
import com.sun.jdi.StringReference;
import com.sun.jdi.ThreadReference;
import com.sun.jdi.Value;
import com.sun.jdi.VirtualMachine;
import com.sun.jdi.event.BreakpointEvent;
import com.sun.jdi.event.ClassPrepareEvent;
import com.sun.jdi.event.Event;
import com.sun.jdi.event.EventIterator;
import com.sun.jdi.event.EventQueue;
import com.sun.jdi.event.EventSet;
import com.sun.jdi.request.BreakpointRequest;
import com.sun.jdi.request.ClassPrepareRequest;
import com.sun.jdi.request.EventRequest;
import com.sun.jdi.request.EventRequestManager;

import java.util.List;
import java.util.Map;

public final class CocosGameThreadInvoke {
    private static final String GAME_THREAD_PUMP = "com.cocos.lib.CocosHelper";
    private static final String BRIDGE = "com.cocos.lib.CocosJavascriptJavaBridge";
    private static final long WAIT_MILLIS = 8_000;

    private CocosGameThreadInvoke() { }

    public static void main(String[] args) throws Exception {
        if (args.length != 2) {
            throw new IllegalArgumentException("Usage: CocosGameThreadInvoke <port> <javascript>");
        }

        var connector = Bootstrap.virtualMachineManager().attachingConnectors().stream()
            .filter(item -> item.name().equals("com.sun.jdi.SocketAttach"))
            .findFirst()
            .orElseThrow(() -> new IllegalStateException("JDI SocketAttach connector unavailable."));
        Map<String, com.sun.jdi.connect.Connector.Argument> connectArgs = connector.defaultArguments();
        connectArgs.get("hostname").setValue("127.0.0.1");
        connectArgs.get("port").setValue(args[0]);
        var timeoutArg = connectArgs.get("timeout");
        if (timeoutArg != null) timeoutArg.setValue("5000");
        var suspendArg = connectArgs.get("suspend");
        if (suspendArg != null) suspendArg.setValue("true");

        VirtualMachine vm = connector.attach(connectArgs);
        try {
            log("JDWP attached.");
            EventRequestManager requests = vm.eventRequestManager();
            ReferenceType helper = loadedClass(vm, GAME_THREAD_PUMP);
            if (helper == null) {
                ClassPrepareRequest prepare = requests.createClassPrepareRequest();
                prepare.addClassFilter(GAME_THREAD_PUMP);
                prepare.setSuspendPolicy(EventRequest.SUSPEND_EVENT_THREAD);
                prepare.enable();
                vm.resume();
                helper = awaitClass(vm.eventQueue(), prepare);
                prepare.disable();
                if (helper == null) throw new IllegalStateException("CocosHelper did not load in time.");
            }
            log("CocosHelper loaded.");

            List<Method> pumps = helper.methodsByName("flushTasksOnGameThread", "()V");
            if (pumps.isEmpty()) throw new IllegalStateException("Cocos game-thread callback pump not found.");
            Location location = pumps.get(0).location();
            BreakpointRequest breakpoint = requests.createBreakpointRequest(location);
            breakpoint.setSuspendPolicy(EventRequest.SUSPEND_ALL);
            breakpoint.enable();
            log("Waiting for flushTasksOnGameThread on the Cocos thread.");
            vm.resume();

            EventQueue queue = vm.eventQueue();
            long deadline = System.currentTimeMillis() + WAIT_MILLIS;
            while (System.currentTimeMillis() < deadline) {
                EventSet set = queue.remove(Math.min(2_000, deadline - System.currentTimeMillis()));
                if (set == null) continue;
                boolean handled = false;
                try {
                    EventIterator iterator = set.eventIterator();
                    while (iterator.hasNext()) {
                        Event event = iterator.nextEvent();
                        if (!(event instanceof BreakpointEvent hit) || hit.request() != breakpoint) continue;
                        log("Cocos game-thread callback reached.");
                        ThreadReference gameThread = hit.thread();
                        ReferenceType bridgeType = loadedClass(vm, BRIDGE);
                        if (bridgeType == null) {
                            // ART can keep one invoke active until the breakpoint event
                            // is resumed. Load the bridge in this callback, then invoke
                            // JavaScript from a later callback to avoid nested invokes.
                            ReferenceType activity = loadedClass(vm, "com.cocos.game.AppActivity");
                            ClassLoaderReference loader = activity == null ? null : activity.classLoader();
                            if (loader == null) throw new IllegalStateException("AppActivity classloader is unavailable.");
                            List<Method> loadMethods = loader.referenceType().methodsByName(
                                "loadClass", "(Ljava/lang/String;)Ljava/lang/Class;");
                            if (loadMethods.isEmpty()) throw new IllegalStateException("ClassLoader.loadClass(String) not found.");
                            Value loaded = loader.invokeMethod(
                                gameThread,
                                loadMethods.get(0),
                                List.of(vm.mirrorOf(BRIDGE)),
                                com.sun.jdi.ObjectReference.INVOKE_SINGLE_THREADED);
                            if (!(loaded instanceof ClassObjectReference)) {
                                throw new IllegalStateException("ClassLoader did not return the Cocos bridge class.");
                            }
                            log("Cocos bridge loaded; waiting for the next callback before invoking JavaScript.");
                            continue;
                        }
                        breakpoint.disable();
                        if (!(bridgeType instanceof ClassType bridge)) {
                            throw new IllegalStateException("Cocos bridge is not a Java class type.");
                        }
                        List<Method> evalMethods = bridge.methodsByName("evalString", "(Ljava/lang/String;)I");
                        if (evalMethods.isEmpty()) throw new IllegalStateException("Cocos evalString(String) not found.");

                        StringReference js = vm.mirrorOf(args[1]);
                        Value result = bridge.invokeMethod(
                            gameThread,
                            evalMethods.get(0),
                            List.of(js),
                            com.sun.jdi.ObjectReference.INVOKE_SINGLE_THREADED);
                        System.out.println("Cocos evalString returned: " + result);
                        System.out.println("Invocation ran from CocosHelper.flushTasksOnGameThread.");
                        System.out.flush();
                        handled = true;
                        return;
                    }
                } finally {
                    set.resume();
                }
                if (handled) return;
            }
            throw new IllegalStateException("Timed out waiting for the Cocos game-thread callback pump.");
        } finally {
            vm.dispose();
        }
    }

    private static ReferenceType loadedClass(VirtualMachine vm, String name) {
        return vm.classesByName(name).stream().filter(ReferenceType::isPrepared).findFirst().orElse(null);
    }

    private static void log(String message) {
        System.out.println(message);
        System.out.flush();
    }

    private static ReferenceType awaitClass(EventQueue queue, ClassPrepareRequest prepare) throws Exception {
        long deadline = System.currentTimeMillis() + WAIT_MILLIS;
        while (System.currentTimeMillis() < deadline) {
            EventSet set = queue.remove(Math.min(2_000, deadline - System.currentTimeMillis()));
            if (set == null) continue;
            try {
                EventIterator iterator = set.eventIterator();
                while (iterator.hasNext()) {
                    Event event = iterator.nextEvent();
                    if (event instanceof ClassPrepareEvent ready && ready.request() == prepare) {
                        return ready.referenceType();
                    }
                }
            } finally {
                set.resume();
            }
        }
        return null;
    }
}
