"""Bake selected PMX rigid bodies against exported Unity poses, then write a local Unity cache.

Blender --background --factory-startup --python this-file -- --work <work.json>
The mesh, humanoid clip and source PMX stay unchanged; only secondary bones are cached.
"""
import argparse
import json
import math
import pathlib
import re
import struct
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix


def coordinate_map(unity_rest, blender_rest, anchors):
    """Fit an orthogonal engine basis from rest joints; both inputs already use meters."""
    source = unity_rest[anchors, :3, 3]
    target = blender_rest[anchors, :3, 3]
    matrix = np.eye(4)
    source_center, target_center = source.mean(axis=0), target.mean(axis=0)
    u, _, v = np.linalg.svd((source - source_center).T @ (target - target_center))
    matrix[:3, :3] = v.T @ u.T
    matrix[:3, 3] = target_center - matrix[:3, :3] @ source_center
    error = np.max(np.linalg.norm((source @ matrix[:3, :3].T + matrix[:3, 3]) - target, axis=1))
    if error > 0.00002:
        raise ValueError(f"Rest joint coordinate mismatch: {error} m")
    return matrix, float(error)


def animate_from_unity(armature, header, poses, basis, warmup):
    """Key exact source poses before enabling physics; original IK/append constraints stay muted."""
    from mmd_tools.compat import action_compat
    bones = [armature.pose.bones[name] for name in header["bones"]]
    rest = np.asarray(header["rest"]).reshape(-1, 4, 4)
    blender_rest = np.asarray([b.bone.matrix_local for b in bones])
    target = basis @ poses @ np.linalg.inv(rest) @ np.linalg.inv(basis) @ blender_rest
    action = bpy.data.actions.new("Unity humanoid poses")
    active = 0
    for i, bone in enumerate(bones):
        for constraint in bone.constraints:
            constraint.mute = True
        bone.rotation_mode = "QUATERNION"
        parent = header["parents"][i]
        local = np.linalg.inv(poses[:, parent]) @ poses[:, i] if parent >= 0 else poses[:, i]
        moving = np.max(np.abs(local - local[0])) > 0.00001
        indices = range(len(poses)) if moving else [0]
        if moving:
            active += 1
        values = []
        previous = None
        for frame in indices:
            kwargs = {}
            if bone.parent:
                kwargs = {"parent_matrix": Matrix(target[frame, parent]), "parent_matrix_local": bone.parent.bone.matrix_local}
            transform = bone.bone.convert_local_to_pose(Matrix(target[frame, i]), bone.bone.matrix_local, invert=True, **kwargs)
            position, rotation, _ = transform.decompose()
            if previous is not None and rotation.dot(previous) < 0:
                rotation.negate()
            previous = rotation.copy()
            values.append(tuple(position) + tuple(rotation))
        values = np.asarray(values)
        times = np.arange(len(values), dtype=float) + warmup + 1
        # Holding frame zero during warmup gives the skirt and hair a settled initial state.
        times = np.r_[1, times]
        values = np.vstack([values[0], values])
        path = bone.path_from_id()
        for channel in range(7):
            prop = "location" if channel < 3 else "rotation_quaternion"
            curve = action_compat.new_fcurve(action, f"{path}.{prop}", index=channel if channel < 3 else channel - 3)
            curve.keyframe_points.add(len(times))
            curve.keyframe_points.foreach_set("co", np.c_[times, values[:, channel]].ravel())
            for point in curve.keyframe_points:
                point.interpolation = "LINEAR"
            curve.update()
    action_compat.assign_action_to_datablock(armature, action)
    return target, active


def write_cache(path, names, frames, fps):
    """Store local positions and xyzw quaternions; Unity replays these after its Animator."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("wb") as output:
        output.write(struct.pack("<II f II", 0x50444D4D, 1, fps, len(frames), len(names)))
        for name in names:
            data = name.encode("utf-8")
            output.write(struct.pack("<I", len(data)))
            output.write(data)
        output.write(np.asarray(frames, dtype="<f4").tobytes())


def main():
    """Simulate the model's selected cloth and hair bodies using the pinned MMD Tools build."""
    parser = argparse.ArgumentParser()
    parser.add_argument("--work", required=True)
    parser.add_argument("--frames", type=int)
    parser.add_argument("--output")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    repository = pathlib.Path(__file__).resolve().parents[2]
    sys.path[:0] = [str(repository / "tools/vendor/blender_mmd_tools"), str(repository / "tools/vendor/python")]
    import mmd_tools
    from mmd_tools.core.model import Model
    mmd_tools.register()
    config = json.loads(pathlib.Path(args.work).read_text(encoding="utf-8"))
    settings = config["physics"]
    exchange = repository / "tmp/physics" / config["id"]
    header = json.loads((exchange / "poses.json").read_text(encoding="utf-8"))
    poses = np.fromfile(exchange / "poses.bin", dtype="<f4").reshape(header["frames"], len(header["bones"]), 4, 4)
    if args.frames:
        poses = poses[:args.frames]
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    source = repository / next(m["source"] for m in config["models"] if m["role"] == "character")
    bpy.ops.mmd_tools.import_model(filepath=str(source), scale=0.08, types={"MESH", "ARMATURE", "PHYSICS"},
                                   rename_bones=False, clean_model=False, remove_doubles=False, log_level="WARNING")
    armature = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
    root = next(o for o in bpy.context.scene.objects if o.mmd_type == "ROOT")
    model = Model(root)
    blender_rest = np.asarray([armature.data.bones[n].matrix_local for n in header["bones"]])
    rest = np.asarray(header["rest"]).reshape(-1, 4, 4)
    anchors = [header["bones"].index(m["bone"]) for m in config["characterBones"]
               if m["human"] in {"Hips", "Head", "LeftFoot", "RightFoot"}]
    basis, coordinate_error = coordinate_map(rest, blender_rest, anchors)
    warmup = settings["warmupFrames"]
    target, active_bones = animate_from_unity(armature, header, poses, basis, warmup)
    pattern = re.compile(settings["dynamicBonePattern"])
    names = []
    for rigid in model.rigidBodies():
        if rigid.mmd_rigid.type != "0":
            if pattern.search(rigid.mmd_rigid.bone):
                if rigid.mmd_rigid.bone not in names:
                    names.append(rigid.mmd_rigid.bone)
            else:
                rigid.mmd_rigid.type = "0"
    scene = bpy.context.scene
    scene.render.fps = header["fps"]
    scene.frame_start = 1
    scene.frame_end = warmup + len(poses)
    scene.frame_set(1)
    model.build()
    world = scene.rigidbody_world
    world.enabled = True
    world.substeps_per_frame = settings["substeps"]
    world.solver_iterations = settings["solverIterations"]
    world.point_cache.frame_start = 1
    world.point_cache.frame_end = scene.frame_end
    scene.gravity = (0, 0, -9.81)
    index = {n: i for i, n in enumerate(header["bones"])}
    inverse_basis = np.linalg.inv(basis)
    rest_inverse = np.linalg.inv(blender_rest)
    samples = []
    angles = []
    clock = time.monotonic()
    for frame in range(1, scene.frame_end + 1):
        scene.frame_set(frame)
        if frame <= warmup:
            continue
        frame_index = frame - warmup - 1
        evaluated = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
        unity_world = poses[frame_index].astype(float).copy()
        for name in names:
            i = index[name]
            matrix = np.asarray(evaluated.pose.bones[name].matrix)
            unity_world[i] = inverse_basis @ matrix @ rest_inverse[i] @ basis @ rest[i]
        values = []
        for name in names:
            i = index[name]
            parent = header["parents"][i]
            local = np.linalg.inv(unity_world[parent]) @ unity_world[i] if parent >= 0 else unity_world[i]
            position, rotation, scale = Matrix(local).decompose()
            values.append(tuple(position) + (rotation.x, rotation.y, rotation.z, rotation.w))
            original = np.linalg.inv(poses[frame_index, parent]) @ poses[frame_index, i] if parent >= 0 else poses[frame_index, i]
            angle = float(rotation.rotation_difference(Matrix(original).to_quaternion()).angle)
            angles.append(min(angle, 2 * math.pi - angle))
        samples.append(values)
        if frame_index % 60 == 0:
            print(f"PHYSICS {frame_index + 1}/{len(poses)} {time.monotonic() - clock:.1f}s", flush=True)
    data = np.asarray(samples)
    if not np.isfinite(data).all():
        raise ValueError("Non-finite physical bone transforms")
    if np.max(np.abs(data[:, :, :3])) > 1:
        raise ValueError("Physics joint displacement exceeded one meter")
    output = repository / (args.output or settings["cache"])
    write_cache(output, names, data, header["fps"])
    report = {"frames": len(poses), "fps": header["fps"], "bones": names,
              "coordinateMaxErrorMeters": coordinate_error, "animatedBaseBones": active_bones,
              "warmupFrames": warmup, "substeps": world.substeps_per_frame, "solverIterations": world.solver_iterations,
              "angularDifferenceMaxRadians": max(angles), "angularDifferenceMeanRadians": float(np.mean(angles)),
              "elapsedSeconds": time.monotonic() - clock, "cache": str(output)}
    output.with_suffix(".json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print("PHYSICS COMPLETE", json.dumps({k: v for k, v in report.items() if k != "bones"}), flush=True)


if __name__ == "__main__":
    main()
