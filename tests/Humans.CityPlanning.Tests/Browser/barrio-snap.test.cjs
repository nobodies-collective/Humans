const assert = require('node:assert/strict');
const { test } = require('node:test');
const { readFileSync, readdirSync } = require('node:fs');
const { resolve } = require('node:path');
const vm = require('node:vm');
const root = resolve(__dirname, '../../../src/Sections/Humans.CityPlanning/wwwroot/js/city-planning');
const turfRoot = resolve(__dirname, '../../../src/Humans.Web/wwwroot/lib/turf');
const turf = require(resolve(turfRoot, readdirSync(turfRoot)[0], 'turf.min.js'));

// One pixel is one metre near the site.
const origin = [-0.14, 41.7];
const metre = 1 / 111320;
const at = (x, y) => [origin[0] + x * metre, origin[1] + y * metre];
const polygon = (...points) => turf.polygon([[...points, points[0]].map(([x, y]) => at(x, y))]);
const neighbour = polygon([0, 0], [97, 31], [60, 90]);
const own = polygon([200, 200], [240, 200], [240, 240]);
const zone = polygon([-100, -100], [400, -100], [400, 400], [-100, 400]);

function load() {
    const context = {
        appState: {
            activeCampSeasonId: 'own',
            limitZoneGeom: zone,
            campMap: {
                limitZoneGeoJson: JSON.stringify(zone),
                campPolygons: [
                    { campSeasonId: 'own', geoJson: JSON.stringify(own) },
                    { campSeasonId: 'neighbour', geoJson: JSON.stringify(neighbour) },
                ],
            },
        },
        CONFIG: { SNAP_TOLERANCE_PX: 10 }, turf, console,
    };
    vm.createContext(context);
    for (const file of ['shared/camp-geometry.js', 'shared/sound-zone-colors.js', 'barrio-map/geometry.js', 'barrio-map/snap.js']) {
        vm.runInContext(readFileSync(resolve(root, file), 'utf8')
            .replace(/^import[^\n]*;\s*$/gm, '').replaceAll('export ', ''), context);
    }
    return context;
}

const map = {
    project: ([lng, lat]) => ({ x: (lng - origin[0]) / metre, y: (lat - origin[1]) / metre }),
    getSource: () => undefined,
};
const snapAt = (x, y) => {
    const target = load().findSnapTarget(map, { x, y });
    return target && Object.values(map.project(target)).map(Math.round);
};

test('a nearby corner of another barrio wins over its edge', () => {
    assert.deepEqual(snapAt(5, 4), [0, 0]);
});

test('a nearby edge catches a point between corners', () => {
    assert.deepEqual(snapAt(200, -95), [200, -100]);
});

test('nothing snaps out of reach or to the barrio being edited', () => {
    assert.equal(snapAt(200, 50), null);
    assert.equal(snapAt(201, 201), null);
});

test('Alt leaves a dragged corner under the pointer', () => {
    const dragTo = altKey => {
        let placed;
        const mode = load().withDragSnapping({ onDrag() {} });
        const state = {
            dragMoving: true, selectedCoordPaths: ['0.1'],
            feature: { updateCoordinate: (path, lng, lat) => { placed = [path, lng, lat]; } },
        };
        const [lng, lat] = at(5, 4);
        mode.onDrag.call({ map }, state, { point: { x: 5, y: 4 }, lngLat: { lng, lat }, originalEvent: { altKey } });
        return placed;
    };
    assert.deepEqual(dragTo(false), ['0.1', ...at(0, 0)]);
    assert.deepEqual(dragTo(true), ['0.1', ...at(5, 4)]);
});

test('a second click near the corner just placed does not land on it again', () => {
    const placed = [];
    const mode = load().withDrawSnapping({
        onClick(state, e) {
            state.polygon.coordinates[0][state.currentVertexPosition++] = [e.lngLat.lng, e.lngLat.lat];
            placed.push([e.lngLat.lng, e.lngLat.lat]);
        },
    });
    const state = { polygon: { coordinates: [[]] }, currentVertexPosition: 0 };
    for (const [x, y] of [[-5, -4], [-3, 7]]) {
        const [lng, lat] = at(x, y);
        mode.onClick.call({ map }, state, { point: { x, y }, lngLat: { lng, lat }, originalEvent: {} });
    }
    assert.deepEqual(placed, [at(0, 0), at(-3, 7)]);
});

test('a barrio snapped along a neighbour is not reported as overlapping', () => {
    const context = load();
    const [from, to] = [[29, 9], [68, 22]].map(([x, y]) => context.findSnapTarget(map, { x, y }));
    const camp = turf.polygon([[from, to, at(68, -30), at(29, -30), from]]);
    assert.ok(turf.intersect(turf.featureCollection([camp, neighbour])));
    assert.equal(context.overlapsOtherCamps(camp), false);
    assert.equal(context.overlapsOtherCamps(polygon([29, 5], [68, 25], [60, 30])), true);
});
