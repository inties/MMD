"""Convert the work's PMX assets to FBX and preserve material bindings for Unity.

Run with Blender --background --factory-startup --python this-file -- --work <json>.
The original assets remain untouched; output paths come from the work configuration.
"""
import argparse
import json
import math
import pathlib
import sys

import bpy


def export_model(root, entry):
    """Export render meshes and their armature, excluding MMD physics helpers."""
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    source = root / entry["source"]
    bpy.ops.mmd_tools.import_model(
        filepath=str(source), scale=0.08, types={"MESH", "ARMATURE", "MORPHS"},
        rename_bones=False, clean_model=False, remove_doubles=False,
    )
    objects = [o for o in bpy.context.scene.objects if o.type in {"MESH", "ARMATURE"}]
    materials = []
    for mat in bpy.data.materials:
        if not any(mat == slot.material for obj in objects if obj.type == "MESH" for slot in obj.material_slots):
            continue
        base_node = mat.node_tree.nodes.get("mmd_base_tex") if mat.node_tree else None
        base = base_node.image if base_node else None
        materials.append({
            "name": mat.name,
            "texture": str(pathlib.Path(bpy.path.abspath(base.filepath)).relative_to(root)).replace("\\", "/") if base else "",
            "color": list(mat.mmd_material.diffuse_color) + [mat.mmd_material.alpha],
            "doubleSided": mat.mmd_material.is_double_sided,
        })
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    output = root / entry["output"]
    output.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(output), use_selection=True, object_types={"MESH", "ARMATURE"},
        add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=False,
        axis_forward="-Z", axis_up="Y", path_mode="STRIP",
    )
    bones = [{"name": b.name, "head": list(b.head_local), "parent": b.parent.name if b.parent else ""}
             for obj in objects if obj.type == "ARMATURE" for b in obj.data.bones]
    report = {"materials": materials, "bones": bones,
              "vertices": sum(len(o.data.vertices) for o in objects if o.type == "MESH"),
              "meshes": [{"name": o.name, "bounds": [list(v) for v in o.bound_box]} for o in objects if o.type == "MESH"]}
    output.with_suffix(".json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")


def main():
    """Load pinned MMD Tools locally and convert only configured work assets."""
    parser = argparse.ArgumentParser()
    parser.add_argument("--work", required=True)
    parser.add_argument("--motion-only", action="store_true")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    root = pathlib.Path(__file__).resolve().parents[2]
    sys.path.insert(0, str(root / "tools/vendor/blender_mmd_tools"))
    sys.path.insert(0, str(root / "tools/vendor/python"))
    import mmd_tools
    mmd_tools.register()
    config = json.loads(pathlib.Path(args.work).read_text(encoding="utf-8"))
    if not args.motion_only:
        for entry in config["models"]:
            export_model(root, entry)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(root / config["motion"]))
    armature = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    bpy.context.scene.frame_set(1)
    evaluated = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
    def elements(matrix):
        return [value for row in matrix for value in row]
    reference = [{"name": bone.name,
                  "rest": elements(armature.matrix_world @ bone.matrix_local),
                  "initial": elements(evaluated.matrix_world @ evaluated.pose.bones[bone.name].matrix)}
                 for bone in armature.data.bones]
    mapping = {item["human"]: item["bone"] for item in config["motionBones"]}
    samples = []
    end = round(max(action.frame_range[1] for action in bpy.data.actions))
    for frame in range(end):
        bpy.context.scene.frame_set(frame + 1)
        evaluated = armature.evaluated_get(bpy.context.evaluated_depsgraph_get())
        sample = {"frame": frame}
        for side in ["Left", "Right"]:
            for joint, chain in [("Knee", ["UpperLeg", "LowerLeg", "Foot"]), ("Elbow", ["UpperArm", "LowerArm", "Hand"])]:
                points = [evaluated.pose.bones[mapping[side + part]].matrix.translation for part in chain]
                sample[side.lower() + joint] = math.degrees((points[0] - points[1]).angle(points[2] - points[1]))
        samples.append(sample)
    report = {"fps": bpy.context.scene.render.fps,
              "reference": reference, "jointSamples": samples,
              "actions": [{"name": a.name, "range": list(a.frame_range)} for a in bpy.data.actions],
              "bones": [{"name": b.name, "parent": b.parent.name if b.parent else "", "head": list(b.head_local)}
                        for obj in bpy.context.scene.objects if obj.type == "ARMATURE" for b in obj.data.bones]}
    (root / config["motion"]).with_suffix(".json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
