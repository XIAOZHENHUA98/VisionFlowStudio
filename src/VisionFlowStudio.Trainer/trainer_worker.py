#!/usr/bin/env python3
"""Isolated YOLO training worker used by VisionFlowStudio.Trainer."""

import argparse
import datetime as dt
import hashlib
import json
import os
import shutil
import sys
import traceback
import zipfile
from pathlib import Path

# The training worker must never mutate its active Python environment. Missing
# dependencies are reported instead of being installed while DLLs are loaded.
os.environ["YOLO_AUTOINSTALL"] = "false"


EVENT_PREFIX = "VFS_EVENT:"


def emit(event_type, message="", progress=-1, **values):
    payload = {"type": event_type, "message": message, "progress": progress}
    payload.update(values)
    print(EVENT_PREFIX + json.dumps(payload, ensure_ascii=False), flush=True)


def json_value(value):
    if value is None or isinstance(value, (str, int, float, bool)):
        return value
    if isinstance(value, dict):
        return {str(key): json_value(item) for key, item in value.items()}
    if isinstance(value, (list, tuple)):
        return [json_value(item) for item in value]
    try:
        return float(value)
    except (TypeError, ValueError):
        return str(value)


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def class_list(names):
    if isinstance(names, dict):
        return [str(names[key]) for key in sorted(names, key=lambda item: int(item))]
    return [str(item) for item in (names or [])]


def build_package(output_root, run_name, onnx_path, pt_path, names, metrics, settings, task="detect", run_folder=None, include_pt=False):
    stamp = dt.datetime.now().strftime("%Y%m%d_%H%M%S")
    package_folder = Path(output_root).resolve() / "models" / f"{run_name}_{stamp}"
    package_folder.mkdir(parents=True, exist_ok=False)
    model_target = package_folder / "model.onnx"
    shutil.copy2(str(onnx_path), str(model_target))
    labels = class_list(names)
    (package_folder / "labels.json").write_text(json.dumps(labels, ensure_ascii=False, indent=2), encoding="utf-8")
    (package_folder / "classes.txt").write_text("\n".join(labels) + ("\n" if labels else ""), encoding="utf-8")
    (package_folder / "metrics.json").write_text(json.dumps(json_value(metrics), ensure_ascii=False, indent=2), encoding="utf-8")
    if include_pt and pt_path and Path(pt_path).is_file():
        shutil.copy2(str(pt_path), str(package_folder / "best.pt"))
    if run_folder:
        for file_name in ("results.csv", "results.png", "confusion_matrix.png", "confusion_matrix_normalized.png"):
            source = Path(run_folder) / file_name
            if source.is_file():
                shutil.copy2(str(source), str(package_folder / file_name))
                if file_name == "results.png":
                    shutil.copy2(str(source), str(package_folder / "preview.png"))

    contracts = {
        "detect": ["classId", "className", "score", "x", "y", "width", "height"],
        "segment": ["classId", "className", "score", "box", "polygon"],
        "classify": ["classId", "className", "score", "rank"],
        "pose": ["classId", "className", "score", "box", "keypoints"],
        "obb": ["classId", "className", "score", "centerX", "centerY", "width", "height", "angle", "corners"],
    }
    manifest = {
        "schemaVersion": 1,
        "packageType": "VisionFlowYolo",
        "task": task,
        "modelFamily": "YOLO11",
        "createdUtc": dt.datetime.now(dt.timezone.utc).isoformat(),
        "modelFile": "model.onnx",
        "modelSha256": sha256(model_target),
        "input": {"layout": "NCHW", "width": int(settings["imgsz"]), "height": int(settings["imgsz"]), "color": "RGB"},
        "classes": [{"id": index, "name": name} for index, name in enumerate(labels)],
        "training": json_value(settings),
        "metricsFile": "metrics.json",
        "outputContract": contracts[task],
    }
    (package_folder / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    package_path = package_folder.with_suffix(".vfmodel")
    with zipfile.ZipFile(str(package_path), "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for source in package_folder.rglob("*"):
            if source.is_file():
                archive.write(str(source), str(source.relative_to(package_folder)))
    return model_target, package_path


def check_environment(require_onnxslim=False):
    import cv2
    import onnx
    import onnxruntime
    import torch
    import ultralytics
    try:
        import onnxslim
        onnx_slim = getattr(onnxslim, "__version__", "installed")
    except ImportError:
        onnx_slim = "not installed"
    if require_onnxslim and onnx_slim == "not installed":
        raise RuntimeError("已启用简化ONNX，但当前Python环境未安装onnxslim。请先在训练外部完成环境配置。")

    cuda = bool(torch.cuda.is_available())
    devices = []
    if cuda:
        devices = [torch.cuda.get_device_name(index) for index in range(torch.cuda.device_count())]
    message = "Ultralytics {0} / PyTorch {1} / {2}".format(
        ultralytics.__version__, torch.__version__, "GPU: " + ", ".join(devices) if devices else "CPU"
    )
    emit("environment", message, 100, python=sys.executable, ultralytics=ultralytics.__version__, torch=torch.__version__, cv2=cv2.__version__, onnx=onnx.__version__, onnxruntime=onnxruntime.__version__, onnxslim=onnx_slim, cuda=cuda, devices=devices)


def run_training(args):
    data_path = Path(args.data).resolve()
    if args.task == "classify":
        if not data_path.is_dir():
            raise FileNotFoundError("分类数据集目录不存在：" + str(data_path))
    elif not data_path.is_file():
        raise FileNotFoundError("数据集配置不存在：" + str(data_path))
    output_root = Path(args.output).resolve()
    output_root.mkdir(parents=True, exist_ok=True)

    emit("phase", "正在检查训练环境", 1)
    check_environment(args.simplify)
    from ultralytics import YOLO
    import ultralytics

    model_source = args.model
    if os.path.isabs(model_source) and not Path(model_source).is_file():
        raise FileNotFoundError("基础模型不存在：" + model_source)
    emit("phase", "正在加载基础模型：" + model_source, 4)
    model = YOLO(model_source)
    model_task = str(getattr(model, "task", "") or "").lower()
    if model_task and model_task != args.task:
        raise ValueError("基础模型任务为 {0}，当前选择任务为 {1}，请使用匹配的YOLO11模型。".format(model_task, args.task))

    def on_epoch_end(trainer):
        epoch = int(getattr(trainer, "epoch", 0)) + 1
        total = max(1, int(getattr(trainer, "epochs", args.epochs)))
        progress = 5 + epoch / total * 78
        emit("progress", "训练进度：{0}/{1} epoch".format(epoch, total), progress, epoch=epoch, epochs=total)

    try:
        model.add_callback("on_train_epoch_end", on_epoch_end)
    except Exception:
        emit("log", "当前Ultralytics版本未启用结构化epoch回调，将继续显示原始训练日志。")

    train_options = {
        "data": str(data_path),
        "epochs": args.epochs,
        "batch": args.batch,
        "imgsz": args.imgsz,
        "workers": args.workers,
        "optimizer": args.optimizer,
        "patience": args.patience,
        "seed": args.seed,
        "amp": args.amp,
        "cache": args.cache,
        "project": str(output_root / "runs"),
        "name": args.name,
        "exist_ok": False,
        "verbose": True,
    }
    if args.device != "auto":
        train_options["device"] = args.device
    emit("phase", "开始YOLO11 {0}训练".format(args.task), 5)
    model.train(**train_options)
    trainer = model.trainer
    run_folder = Path(trainer.save_dir).resolve()
    best_path = Path(trainer.best).resolve()
    if not best_path.is_file():
        best_path = run_folder / "weights" / "best.pt"
    if not best_path.is_file():
        raise FileNotFoundError("训练结束但未找到best.pt：" + str(best_path))

    emit("phase", "正在使用best.pt执行最终验证", 86)
    best_model = YOLO(str(best_path))
    best_task = str(getattr(best_model, "task", "") or "").lower()
    if best_task and best_task != args.task:
        raise ValueError("训练结果任务与请求不一致：{0} != {1}".format(best_task, args.task))
    val_options = {"data": str(data_path), "imgsz": args.imgsz, "verbose": True}
    if args.device != "auto":
        val_options["device"] = args.device
    validation = best_model.val(**val_options)
    metrics = getattr(validation, "results_dict", {}) or {}

    emit("phase", "正在使用CPU导出ONNX模型（不会自动安装依赖）", 92)
    export_options = {"format": "onnx", "imgsz": args.imgsz, "dynamic": args.dynamic, "simplify": args.simplify, "opset": 12, "device": "cpu"}
    exported = best_model.export(**export_options)
    if isinstance(exported, (list, tuple)):
        exported = exported[0]
    onnx_path = Path(str(exported)).resolve()
    if not onnx_path.is_file():
        raise FileNotFoundError("ONNX导出完成但文件不存在：" + str(onnx_path))

    settings = {
        "ultralyticsVersion": ultralytics.__version__, "task": args.task, "baseModel": model_source, "dataset": str(data_path),
        "epochs": args.epochs, "batch": args.batch, "imgsz": args.imgsz, "workers": args.workers,
        "device": args.device, "optimizer": args.optimizer, "patience": args.patience, "seed": args.seed,
        "amp": args.amp, "cache": args.cache, "dynamicOnnx": args.dynamic, "simplifyOnnx": args.simplify,
        "onnxExportDevice": "cpu", "ultralyticsAutoInstall": False,
    }
    emit("phase", "正在生成VisionFlow模型包", 97)
    model_target, package_path = build_package(
        output_root, args.name, onnx_path, best_path, best_model.names, metrics, settings, task=args.task,
        run_folder=run_folder, include_pt=args.include_pt,
    )
    emit("completed", "训练、验证、ONNX导出和模型打包已完成", 100, model_path=str(model_target), package_path=str(package_path), best_pt=str(best_path))


def self_test(output):
    root = Path(output).resolve()
    root.mkdir(parents=True, exist_ok=True)
    dummy = root / "self-test.onnx"
    dummy.write_bytes(b"visionflow-onnx-self-test")
    settings = {"imgsz": 640, "epochs": 1, "batch": 1, "device": "cpu"}
    packages = {}
    model_path = package_path = None
    for task in ("detect", "segment", "classify", "pose", "obb"):
        model_path, package_path = build_package(root, "SelfTest_" + task, dummy, None, {0: "scratch", 1: "dent"}, {"score": 0.9}, settings, task=task)
        manifest = json.loads((Path(model_path).parent / "manifest.json").read_text(encoding="utf-8"))
        if manifest.get("task") != task or not manifest.get("outputContract"):
            raise ValueError("模型包任务契约自检失败：" + task)
        packages[task] = str(package_path)
    emit("completed", "五任务模型包自检通过", 100, model_path=str(model_path), package_path=str(package_path), packages=packages)


def parse_args():
    parser = argparse.ArgumentParser(description="VisionFlow YOLO training worker")
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--self-test", default="")
    parser.add_argument("--data", default="")
    parser.add_argument("--task", choices=("detect", "segment", "classify", "pose", "obb"), default="detect")
    parser.add_argument("--model", default="yolo11n.pt")
    parser.add_argument("--output", default="")
    parser.add_argument("--name", default="DefectModel")
    parser.add_argument("--epochs", type=int, default=100)
    parser.add_argument("--batch", type=int, default=8)
    parser.add_argument("--imgsz", type=int, default=640)
    parser.add_argument("--workers", type=int, default=0)
    parser.add_argument("--device", default="auto")
    parser.add_argument("--optimizer", default="auto")
    parser.add_argument("--patience", type=int, default=50)
    parser.add_argument("--seed", type=int, default=0)
    parser.add_argument("--amp", action="store_true")
    parser.add_argument("--cache", action="store_true")
    parser.add_argument("--dynamic", action="store_true")
    parser.add_argument("--simplify", action="store_true")
    parser.add_argument("--include-pt", action="store_true")
    return parser.parse_args()


def main():
    args = parse_args()
    if args.check:
        check_environment(args.simplify)
    elif args.self_test:
        self_test(args.self_test)
    else:
        if not args.data or not args.output:
            raise ValueError("训练模式必须提供--data和--output。")
        run_training(args)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        emit("error", "训练工作进程失败：" + str(exc))
        traceback.print_exc()
        sys.exit(1)
