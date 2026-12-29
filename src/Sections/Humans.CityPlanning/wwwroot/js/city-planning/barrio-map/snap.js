// Pulls a dragged or newly drawn corner onto nearby sound zone and barrio outlines. Hold Alt to place freely.
import { appState } from './state.js';
import { CONFIG } from './config.js';
import { getAreaFeatures, getCachedFeature } from './geometry.js';

// The zone outlines have many points and this runs on every pointer move, so parse them once.
let zoneJson = null, zones = [];

function* targetRings() {
    const { limitZoneGeoJson, campPolygons } = appState.campMap;
    if (limitZoneGeoJson !== zoneJson) {
        zones = limitZoneGeoJson ? getAreaFeatures(JSON.parse(limitZoneGeoJson)) : [];
        zoneJson = limitZoneGeoJson;
    }
    const camps = campPolygons
        .filter(p => p.campSeasonId !== appState.activeCampSeasonId)
        .map(getCachedFeature);
    for (const feature of [...zones, ...camps]) {
        const { type, coordinates } = feature?.geometry ?? {};
        if (type === 'Polygon') yield* coordinates;
        else if (type === 'MultiPolygon') yield* coordinates.flat();
    }
}

/** Nearest outline corner within reach, else the nearest point on an outline, as [lng, lat]; null when none. */
export function findSnapTarget(map, point) {
    let corner = null, edge = null;
    let cornerDistance = CONFIG.SNAP_TOLERANCE_PX, edgeDistance = CONFIG.SNAP_TOLERANCE_PX;
    for (const ring of targetRings()) {
        let previous = null;
        ring.forEach((position, i) => {
            const pixel = map.project([position[0], position[1]]);
            const distance = Math.hypot(pixel.x - point.x, pixel.y - point.y);
            if (distance < cornerDistance) { cornerDistance = distance; corner = [position[0], position[1]]; }
            if (previous) {
                const dx = pixel.x - previous.x, dy = pixel.y - previous.y;
                const along = ((point.x - previous.x) * dx + (point.y - previous.y) * dy) / (dx * dx + dy * dy || 1);
                const t = Math.min(1, Math.max(0, along));
                const gap = Math.hypot(previous.x + t * dx - point.x, previous.y + t * dy - point.y);
                if (gap < edgeDistance) {
                    const from = ring[i - 1];
                    edgeDistance = gap;
                    edge = [from[0] + t * (position[0] - from[0]), from[1] + t * (position[1] - from[1])];
                }
            }
            previous = pixel;
        });
    }
    return corner ?? edge;
}

function showSnapTarget(map, target) {
    map.getSource('snap-target')?.setData({
        type: 'FeatureCollection',
        features: target ? [{ type: 'Feature', properties: {}, geometry: { type: 'Point', coordinates: target } }] : [],
    });
}

/** Where the corner belongs for this event, never on the corner just placed; also marks the target on the map. */
function snap(map, e, lastCorner) {
    let target = e.originalEvent.altKey ? null : findSnapTarget(map, e.point);
    if (target && lastCorner && target[0] === lastCorner[0] && target[1] === lastCorner[1]) target = null;
    showSnapTarget(map, target);
    return target ?? [e.lngLat.lng, e.lngLat.lat];
}

export function withDragSnapping(mode) {
    return {
        ...mode,
        onDrag(state, e) {
            mode.onDrag.call(this, state, e);
            if (!state.dragMoving || state.selectedCoordPaths.length !== 1) return;
            state.feature.updateCoordinate(state.selectedCoordPaths[0], ...snap(this.map, e));
        },
        onMouseUp(state, e) {
            showSnapTarget(this.map, null);
            return mode.onMouseUp.call(this, state, e);
        },
        onTouchEnd(state, e) {
            showSnapTarget(this.map, null);
            return mode.onTouchEnd.call(this, state, e);
        },
        onStop(state) {
            showSnapTarget(this.map, null);
            return mode.onStop.call(this, state);
        },
    };
}

export function withDrawSnapping(mode) {
    // Draw ends the shape on a click at the last corner's exact position, so a second snap there would cut it short.
    const snapped = (map, state, e) => {
        const [lng, lat] = snap(map, e, state.polygon.coordinates[0][state.currentVertexPosition - 1]);
        return Object.create(e, { lngLat: { value: { lng, lat } } });
    };
    return {
        ...mode,
        onMouseMove(state, e) { return mode.onMouseMove.call(this, state, snapped(this.map, state, e)); },
        onClick(state, e) { return mode.onClick.call(this, state, snapped(this.map, state, e)); },
        onTap(state, e) { return mode.onTap.call(this, state, snapped(this.map, state, e)); },
        onStop(state) {
            showSnapTarget(this.map, null);
            return mode.onStop.call(this, state);
        },
    };
}
