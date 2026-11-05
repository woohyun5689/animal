package com.railwayanimals.presentation;

import android.app.Activity;
import android.os.Looper;
import android.view.SurfaceView;
import android.view.View;
import android.view.ViewGroup;
import androidx.annotation.Keep;
import com.google.android.gms.ads.BaseAdView;
import com.unity3d.player.UnityPlayer;
import java.util.concurrent.FutureTask;
import java.util.concurrent.TimeUnit;

/** Measures the two coordinate spaces used by Unity and Activity.addContentView. */
@Keep
public final class RailwayBannerGeometry {
    private RailwayBannerGeometry() {}

    // Native physical pixels: banner parent origin (including padding), followed
    // by Unity's rendering surface origin and size, all in the same window space.
    public static int[] read() {
        Activity activity = UnityPlayer.currentActivity;
        if (activity == null || activity.isFinishing()) return new int[0];
        FutureTask<int[]> query = new FutureTask<>(() -> measure(activity));
        if (Looper.myLooper() == Looper.getMainLooper()) query.run();
        else activity.runOnUiThread(query);
        try {
            return query.get(500, TimeUnit.MILLISECONDS);
        } catch (InterruptedException exception) {
            Thread.currentThread().interrupt();
            return new int[0];
        } catch (Exception exception) {
            query.cancel(false);
            return new int[0];
        }
    }

    private static int[] measure(Activity activity) {
        View content = activity.findViewById(android.R.id.content);
        View surface = findUnitySurface(content);
        if (content == null || surface == null || surface.getWidth() <= 0 || surface.getHeight() <= 0)
            return new int[0];
        int[] parent = new int[2];
        int[] game = new int[2];
        content.getLocationInWindow(parent);
        surface.getLocationInWindow(game);
        return new int[] {
            parent[0] + content.getPaddingLeft(), parent[1] + content.getPaddingTop(),
            game[0], game[1], surface.getWidth(), surface.getHeight()
        };
    }

    private static View findUnitySurface(View view) {
        // A video creative can have its own SurfaceView. It must never be mistaken
        // for the game, even while the banner is invisible before its first layout.
        if (view == null || view instanceof BaseAdView) return null;
        if (view instanceof SurfaceView) return view;
        if (view instanceof ViewGroup) {
            ViewGroup group = (ViewGroup) view;
            for (int i = 0; i < group.getChildCount(); i++) {
                View surface = findUnitySurface(group.getChildAt(i));
                if (surface != null) return surface;
            }
        }
        return null;
    }
}
