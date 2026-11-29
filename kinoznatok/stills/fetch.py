"""Список изображений TMDB для редакторского отбора кадров к викторине."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import json

from kinoznatok.tmdb.fetch import ApiError, media_path, request, working_auth


def fetch_movie(candidate, auth):
    year, movie_id = candidate
    try:
        data = request(f"movie/{movie_id}/images", auth, include_image_language="null")
    except ApiError as exc:
        if exc.code == 404:
            return {"year":year,"movie_id":movie_id,"paths":[]}
        raise
    if data.get("id") != movie_id:
        raise ValueError("TMDB вернул карточку другого фильма.")
    paths = [
        media_path(image, "file_path") for image in data.get("backdrops") or []
        if not image.get("iso_639_1") and image.get("width",0)>=640 and image.get("height",0)>=350
    ]
    return {"year":year,"movie_id":movie_id,"paths":list(dict.fromkeys(path for path in paths if path))[:4]}


def main():
    targets=json.loads(Path(__file__).with_name("targets.json").read_bytes())
    auth=working_auth()
    with ThreadPoolExecutor(max_workers=5) as pool:
        movies=list(pool.map(lambda row: fetch_movie(row,auth),targets))
    payload={"source":"TMDB","type":"backdrop_candidates","records":movies}
    out=Path("out/modern-stills.json")
    out.parent.mkdir(exist_ok=True)
    out.write_text(json.dumps(payload,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(f"Фильмов: {len(movies)}. Кандидатов: {sum(len(x['paths']) for x in movies)}.")


if __name__=="__main__":
    try:
        main()
    except (ApiError, ValueError) as exc:
        raise SystemExit(str(exc)) from None
